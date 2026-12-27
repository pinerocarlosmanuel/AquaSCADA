namespace AquaScada.Core.Models;

/// <summary>Lectura de telemetría ya validada y asociada a su tópico.</summary>
public sealed record TelemetrySample(
    string Topic,
    string Device,
    string Variable,
    double Value,
    string? Unit,
    DateTimeOffset Timestamp);

/// <summary>Punto de una serie temporal.</summary>
public readonly record struct TagSample(DateTimeOffset Timestamp, double Value);

/// <summary>Comando genérico dirigido a un dispositivo (start/stop/open/close/set_level...).</summary>
public sealed record DeviceCommand(string Command, double? Value = null);
