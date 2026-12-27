using System.Collections.Concurrent;
using AquaScada.Core.Models;
using AquaScada.Core.Mqtt;
using MQTTnet.Protocol;

namespace AquaScada.Core.Scada;

/// <summary>Actualización de una señal: muestra recibida + si es conocida/nueva en el catálogo.</summary>
public sealed record TagUpdate(TelemetrySample Sample, bool IsKnown, bool IsNewSignal);

/// <summary>
/// Motor SCADA: mantiene la conexión MQTT, decodifica la telemetría de la planta,
/// alimenta el histórico en memoria y publica los comandos hacia los dispositivos.
/// Los eventos se disparan en hilos de fondo; quien los consuma debe marshallar a su hilo.
/// </summary>
public sealed class ScadaEngine : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, TagHistory> _histories = new(StringComparer.Ordinal);
    private readonly HashSet<string> _dynamicSignals = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private MqttBus? _bus;
    private long _messagesReceived;
    private bool _connected;
    private bool _disposed;

    public PlantCatalog Catalog { get; }
    public string ClientId { get; private set; } = "";
    public bool IsConnected => _bus?.IsConnected == true;
    public long MessagesReceived => Interlocked.Read(ref _messagesReceived);

    /// <summary>Llegó una lectura válida de telemetría.</summary>
    public event Action<TagUpdate>? TagUpdated;

    /// <summary>Mensaje recibido en un tópico de telemetría pero con payload inválido.</summary>
    public event Action<string, string>? MalformedMessage;

    /// <summary>Comando publicado correctamente: (dispositivo, payload JSON).</summary>
    public event Action<string, string>? CommandPublished;

    /// <summary>Cambio de estado de conexión: (conectado, detalle). Detalle null = desconexión solicitada.</summary>
    public event Action<bool, string?>? ConnectionChanged;

    /// <summary>Error operativo (p. ej. no se pudo publicar un comando).</summary>
    public event Action<string>? EngineError;

    public ScadaEngine(PlantCatalog? catalog = null)
    {
        Catalog = catalog ?? PlantCatalog.Default;
    }

    public async Task ConnectAsync(string host, int port, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await DisconnectCoreAsync(raiseEvent: false).ConfigureAwait(false);

        var bus = new MqttBus(host, port, $"aquascada-{Guid.NewGuid():N}"[..24]);
        bus.MessageReceived += OnBusMessage;
        bus.ConnectionLost += OnBusConnectionLost;
        ClientId = bus.ClientId;
        _bus = bus;

        try
        {
            await bus.ConnectAsync(new[] { PlantTopics.AllTelemetry }, ct).ConfigureAwait(false);
        }
        catch
        {
            bus.MessageReceived -= OnBusMessage;
            bus.ConnectionLost -= OnBusConnectionLost;
            _bus = null;
            ClientId = "";
            await bus.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        _connected = true;
        ConnectionChanged?.Invoke(true, $"{host}:{port}");
    }

    public Task DisconnectAsync() => DisconnectCoreAsync(raiseEvent: true);

    private async Task DisconnectCoreAsync(bool raiseEvent)
    {
        var bus = Interlocked.Exchange(ref _bus, null);
        if (bus != null)
        {
            bus.MessageReceived -= OnBusMessage;
            bus.ConnectionLost -= OnBusConnectionLost;
            await bus.DisconnectAsync().ConfigureAwait(false);
            await bus.DisposeAsync().ConfigureAwait(false);
        }

        var wasConnected = _connected;
        _connected = false;
        if (raiseEvent && wasConnected)
        {
            ConnectionChanged?.Invoke(false, null);
        }
    }

    /// <summary>Publica un comando al dispositivo. Devuelve false si no hay conexión o falla el envío.</summary>
    public async Task<bool> SendCommandAsync(string device, string command, double? value = null, CancellationToken ct = default)
    {
        var bus = _bus;
        if (bus == null || !bus.IsConnected)
        {
            return false;
        }

        var payload = CommandCodec.Encode(command, value);
        try
        {
            await bus.PublishAsync(
                PlantTopics.Command(device),
                payload,
                retain: false,
                qos: MqttQualityOfServiceLevel.AtLeastOnce,
                ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            EngineError?.Invoke($"No se pudo publicar el comando: {ex.GetBaseException().Message}");
            return false;
        }

        CommandPublished?.Invoke(device, payload);
        return true;
    }

    /// <summary>Histórico en memoria de una señal (null si nunca ha llegado).</summary>
    public TagHistory? GetHistory(string topic) => _histories.GetValueOrDefault(topic);

    private void OnBusMessage(string topic, string payload)
    {
        // Los comandos que la app publica también vuelven por la suscripción comodín: se ignoran.
        if (PlantTopics.ParseCommandDevice(topic) != null)
        {
            return;
        }

        Interlocked.Increment(ref _messagesReceived);

        if (!TelemetryParser.TryParse(topic, payload, out var sample, out var error) || sample is null)
        {
            MalformedMessage?.Invoke(topic, error);
            return;
        }

        var isNewSignal = false;
        if (Catalog.FindByTopic(topic) is null)
        {
            lock (_gate)
            {
                isNewSignal = _dynamicSignals.Add(topic);
            }
        }

        var history = _histories.GetOrAdd(topic, _ => new TagHistory());
        history.Add(new TagSample(sample.Timestamp, sample.Value));

        var isKnown = !isNewSignal || Catalog.FindByTopic(topic) is not null;
        TagUpdated?.Invoke(new TagUpdate(sample, isKnown, isNewSignal));
    }

    private void OnBusConnectionLost(string reason)
    {
        _connected = false;
        ConnectionChanged?.Invoke(false, reason);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await DisconnectCoreAsync(raiseEvent: false).ConfigureAwait(false);
    }
}
