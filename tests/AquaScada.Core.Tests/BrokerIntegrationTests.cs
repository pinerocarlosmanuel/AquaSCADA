using System.Net.Sockets;
using AquaScada.Core.Mqtt;
using AquaScada.Core.Scada;
using Xunit;

namespace AquaScada.Core.Tests;

/// <summary>
/// Pruebas de integración contra un broker MQTT real en localhost:1883.
/// Si el broker no está disponible, la prueba se omite silenciosamente para no romper CI.
/// </summary>
public class BrokerIntegrationTests
{
    [Fact]
    public async Task Engine_RecibeTelemetriaYPublicaComandosPorMqtt()
    {
        if (!await IsBrokerAvailableAsync())
        {
            return;
        }

        var device = "test_dev";
        var variable = "senal";
        var topic = PlantTopics.Telemetry(device, variable);
        var suffix = Guid.NewGuid().ToString("N")[..8];

        await using var engine = new ScadaEngine();
        var updates = new List<TagUpdate>();
        engine.TagUpdated += u =>
        {
            lock (updates)
            {
                updates.Add(u);
            }
        };

        await engine.ConnectAsync("localhost", 1883);

        await using var publisher = new MqttBus("localhost", 1883, $"aquascada-t1-{suffix}");
        await publisher.ConnectAsync(Array.Empty<string>());
        await publisher.PublishAsync(topic, TelemetryEncoder.Encode(42.5, "u"));

        await WaitUntilAsync(() =>
        {
            lock (updates)
            {
                return updates.Any(u => u.Sample.Topic == topic && Math.Abs(u.Sample.Value - 42.5) < 0.001);
            }
        });
        lock (updates)
        {
            var received = updates.First(u => u.Sample.Topic == topic);
            Assert.True(received.IsNewSignal);
            Assert.Equal(device, received.Sample.Device);
            Assert.Equal(variable, received.Sample.Variable);
            Assert.Equal("u", received.Sample.Unit);
        }

        Assert.NotNull(engine.GetHistory(topic));
        Assert.True(engine.MessagesReceived >= 1);

        // Comandos: el engine publica y un suscriptor independiente lo recibe.
        var commandTopic = PlantTopics.Command(device);
        var receivedCommand = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var observer = new MqttBus("localhost", 1883, $"aquascada-t2-{suffix}");
        observer.MessageReceived += (t, p) =>
        {
            if (t == commandTopic)
            {
                receivedCommand.TrySetResult(p);
            }
        };
        await observer.ConnectAsync(new[] { commandTopic });

        var published = await engine.SendCommandAsync(device, PlantSignals.SetLevel, 77);
        Assert.True(published);

        var completed = await Task.WhenAny(receivedCommand.Task, Task.Delay(3000));
        Assert.Same(receivedCommand.Task, completed);
        Assert.Equal("{\"command\":\"set_level\",\"value\":77}", await receivedCommand.Task);

        // Publicar sobre un tópico cmd no debe procesarse como telemetría ni crear histórico.
        await publisher.PublishAsync(commandTopic, CommandCodec.Encode(PlantSignals.Start));
        await Task.Delay(300);
        lock (updates)
        {
            Assert.DoesNotContain(updates, u => u.Sample.Topic == commandTopic);
        }

        Assert.Null(engine.GetHistory(commandTopic));
    }

    private static async Task<bool> IsBrokerAvailableAsync()
    {
        try
        {
            using var client = new TcpClient();
            var connect = client.ConnectAsync("localhost", 1883);
            var done = await Task.WhenAny(connect, Task.Delay(400));
            return done == connect && client.Connected;
        }
        catch
        {
            return false;
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 3000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(40);
        }
    }
}
