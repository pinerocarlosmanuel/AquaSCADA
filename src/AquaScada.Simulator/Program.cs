using AquaScada.Core.Mqtt;
using AquaScada.Core.Scada;
using AquaScada.Simulator;
using MQTTnet.Protocol;

var opts = SimOptions.Parse(args);
if (opts.ShowHelp)
{
    SimOptions.PrintHelp();
    return 0;
}

if (opts.Error != null)
{
    Console.Error.WriteLine($"Error: {opts.Error}");
    SimOptions.PrintHelp();
    return 2;
}

var sim = new PlantaSimulada(opts.Speed);
var gate = new object();
var publishLock = new SemaphoreSlim(1, 1);
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

sim.Notice += msg => Console.WriteLine($"{Timestamp()} [PLANTA] {msg}");

await using var bus = new MqttBus(opts.Host, opts.Port, $"aquascada-sim-{Guid.NewGuid():N}"[..20]);

bus.MessageReceived += (topic, payload) =>
{
    var device = PlantTopics.ParseCommandDevice(topic);
    if (device == null)
    {
        return;
    }

    if (!CommandCodec.TryDecode(payload, out var cmd) || cmd is null)
    {
        Console.WriteLine($"{Timestamp()} [CMD] Payload inválido en {topic}: {payload}");
        return;
    }

    CommandResult result;
    lock (gate)
    {
        result = sim.ApplyCommand(device, cmd.Command, cmd.Value);
    }

    Console.WriteLine($"{Timestamp()} [CMD] {topic} {payload} → {(result.Accepted ? "OK" : "RECHAZADO")}: {result.Message}");

    // Reflejar el nuevo estado de inmediato (sin esperar al siguiente tick).
    _ = Task.Run(async () =>
    {
        try
        {
            await PublishSnapshotAsync(bus, sim, gate, publishLock, includeQuality: true, cts.Token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.WriteLine($"{Timestamp()} [WARN] No se pudo publicar el estado tras el comando: {ex.GetBaseException().Message}");
        }
    });
};

try
{
    await bus.ConnectAsync(new[] { PlantTopics.AllCommands }, cts.Token);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"ERROR: no se pudo conectar al broker MQTT {opts.Host}:{opts.Port} — {ex.GetBaseException().Message}");
    Console.Error.WriteLine("Verifica que el broker (Mosquitto) esté en ejecución, p. ej.:  mosquitto -v");
    return 1;
}

Console.WriteLine("╔══════════════════════════════════════════════════════════════════════╗");
Console.WriteLine("║  AquaSCADA · Simulador de la red de bombeo de agua de la UCI         ║");
Console.WriteLine("╚══════════════════════════════════════════════════════════════════════╝");
Console.WriteLine($"  Broker MQTT : {opts.Host}:{opts.Port}  (cliente {bus.ClientId})");
Console.WriteLine($"  Publicación : cada {opts.IntervalMs} ms · aceleración x{opts.Speed:0.#}");
Console.WriteLine($"  Telemetría  : {PlantTopics.Root}/{{dispositivo}}/{{variable}}  (retain=true)");
Console.WriteLine($"  Comandos    : {PlantTopics.AllCommands}");
Console.WriteLine("  Ctrl+C para detener.");
Console.WriteLine();

var tick = 0;
try
{
    await PublishSnapshotAsync(bus, sim, gate, publishLock, includeQuality: true, cts.Token);

    while (!cts.IsCancellationRequested)
    {
        await Task.Delay(opts.IntervalMs, cts.Token);
        tick++;

        bool includeQuality = tick % 3 == 0;
        string status;
        lock (gate)
        {
            sim.Step(opts.IntervalMs / 1000.0);
            status = FormatStatus(sim);
        }

        await PublishSnapshotAsync(bus, sim, gate, publishLock, includeQuality, cts.Token);
        Console.WriteLine($"{Timestamp()} {status}");
    }
}
catch (OperationCanceledException)
{
    // detención solicitada con Ctrl+C
}
finally
{
    await bus.DisconnectAsync();
    Console.WriteLine();
    Console.WriteLine("Simulador detenido.");
}

return 0;

static string Timestamp() => DateTime.Now.ToString("HH:mm:ss");

static string FormatStatus(PlantaSimulada sim) => FormattableString.Invariant(
    $"[{sim.HoraSimulada:hh\\:mm}] Tanque {sim.Nivel,5:F1}% ({sim.Volumen,4:F0} m³, obj {sim.SetpointNivel:F0}%) | Rincón 5 {(sim.Rincon5On ? "ON " : "off")} {sim.CaudalRincon5,5:F1} m³/h{(sim.AutoRincon5 ? "" : "*")} | Ariguanabo {(sim.AriguanaboOn ? "ON " : "off")} {sim.CaudalAriguanabo,5:F1} m³/h | Bombeo campus {(sim.BombeoOn ? "ON " : "off")} {sim.CaudalBombeo,5:F1} m³/h{(sim.AutoBombeo ? "" : "*")} {sim.Presion:F2} bar | Hoy {sim.VolumenDia,5:F0} m³");

static async Task PublishSnapshotAsync(
    MqttBus bus,
    PlantaSimulada sim,
    object gate,
    SemaphoreSlim publishLock,
    bool includeQuality,
    CancellationToken ct)
{
    TelemetryPoint[] points;
    lock (gate)
    {
        points = sim.Snapshot(includeQuality).ToArray();
    }

    await publishLock.WaitAsync(ct);
    try
    {
        foreach (var p in points)
        {
            var topic = PlantTopics.Telemetry(p.Device, p.Variable);
            var payload = TelemetryEncoder.Encode(p.Value, p.Unit);
            await bus.PublishAsync(topic, payload, retain: true, MqttQualityOfServiceLevel.AtMostOnce, ct);
        }
    }
    finally
    {
        publishLock.Release();
    }
}
