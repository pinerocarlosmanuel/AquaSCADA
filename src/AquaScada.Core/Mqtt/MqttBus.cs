using System.Text;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;

namespace AquaScada.Core.Mqtt;

/// <summary>
/// Envoltorio de bajo nivel sobre MQTTnet 4: conexión TCP al broker, suscripción,
/// publicación y eventos de mensajes/desconexión. Lo usan tanto la app como el simulador.
/// </summary>
public sealed class MqttBus : IAsyncDisposable
{
    private readonly IMqttClient _client;
    private readonly MqttClientOptions _options;
    private bool _manualDisconnect;
    private bool _disposed;

    /// <summary>Mensaje recibido: (tópico, payload UTF-8). Se invoca en un hilo de fondo.</summary>
    public event Action<string, string>? MessageReceived;

    /// <summary>La conexión se perdió de forma inesperada (no por <see cref="DisconnectAsync"/>).</summary>
    public event Action<string>? ConnectionLost;

    public string Host { get; }
    public int Port { get; }
    public string ClientId { get; }
    public bool IsConnected => _client.IsConnected;

    public MqttBus(string host, int port, string? clientId = null)
    {
        Host = host;
        Port = port;
        ClientId = clientId ?? $"aquascada-{Guid.NewGuid():N}"[..24];

        _client = new MqttFactory().CreateMqttClient();
        _client.ApplicationMessageReceivedAsync += OnMessageAsync;
        _client.DisconnectedAsync += OnDisconnectedAsync;

        _options = new MqttClientOptionsBuilder()
            .WithTcpServer(host, port)
            .WithClientId(ClientId)
            .WithCleanSession()
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(15))
            .WithTimeout(TimeSpan.FromSeconds(5))
            .Build();
    }

    /// <summary>Conecta al broker y se suscribe a los filtros indicados (QoS 0).</summary>
    public async Task ConnectAsync(IEnumerable<string> topicFilters, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_client.IsConnected)
        {
            return;
        }

        _manualDisconnect = false;
        await _client.ConnectAsync(_options, ct).ConfigureAwait(false);

        var builder = new MqttClientSubscribeOptionsBuilder();
        var any = false;
        foreach (var filter in topicFilters)
        {
            any = true;
            var topic = filter;
            builder.WithTopicFilter(f => f
                .WithTopic(topic)
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce));
        }

        if (any)
        {
            await _client.SubscribeAsync(builder.Build(), ct).ConfigureAwait(false);
        }
    }

    public async Task PublishAsync(
        string topic,
        string payload,
        bool retain = false,
        MqttQualityOfServiceLevel qos = MqttQualityOfServiceLevel.AtMostOnce,
        CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(Encoding.UTF8.GetBytes(payload))
            .WithQualityOfServiceLevel(qos)
            .WithRetainFlag(retain)
            .Build();

        await _client.PublishAsync(message, ct).ConfigureAwait(false);
    }

    public async Task DisconnectAsync(CancellationToken ct = default)
    {
        _manualDisconnect = true;
        if (_disposed || !_client.IsConnected)
        {
            return;
        }

        try
        {
            await _client.DisconnectAsync(new MqttClientDisconnectOptions(), ct).ConfigureAwait(false);
        }
        catch
        {
            // Si el socket ya estaba caído no hay nada que hacer.
        }
    }

    private Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        try
        {
            var topic = e.ApplicationMessage.Topic;
            var payload = e.ApplicationMessage.ConvertPayloadToString();
            MessageReceived?.Invoke(topic, payload ?? "");
        }
        catch
        {
            // Un fallo en un suscriptor no debe romper el bucle de recepción de MQTTnet.
        }

        return Task.CompletedTask;
    }

    private Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs e)
    {
        if (!_manualDisconnect && !_disposed)
        {
            var reason = e.Reason.ToString();
            if (e.Exception != null)
            {
                reason = $"{reason}: {e.Exception.GetBaseException().Message}";
            }

            ConnectionLost?.Invoke(reason);
        }

        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _manualDisconnect = true;
        try
        {
            if (_client.IsConnected)
            {
                await _client.DisconnectAsync(new MqttClientDisconnectOptions()).ConfigureAwait(false);
            }
        }
        catch
        {
            // ignorar errores al cerrar
        }

        _client.Dispose();
    }
}
