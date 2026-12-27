using System.Globalization;

namespace AquaScada.Core.Models;

/// <summary>Tipo de señal de una etiqueta (tag) del proceso.</summary>
public enum TagKind
{
    /// <summary>Valor numérico (nivel, presión, pH, caudal...).</summary>
    Analog,

    /// <summary>Estado discreto (bomba/fuente en marcha o detenida).</summary>
    Boolean,
}

/// <summary>Calidad lógica de una lectura respecto a su rango normal.</summary>
public enum TagStatus
{
    Normal,
    Warning,
}

/// <summary>Definición estática de una señal del SCADA.</summary>
public sealed record TagDefinition
{
    /// <summary>Identificador único, p. ej. "tanque.nivel".</summary>
    public required string Id { get; init; }

    /// <summary>Dispositivo MQTT, p. ej. "rincon5", "tanque" o "bombeo".</summary>
    public required string Device { get; init; }

    /// <summary>Variable MQTT, p. ej. "nivel".</summary>
    public required string Variable { get; init; }

    /// <summary>Nombre descriptivo para la interfaz.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Nombre corto para tarjetas KPI.</summary>
    public string ShortName { get; init; } = "";

    /// <summary>Unidad de ingeniería (%, m³/h, bar, NTU...).</summary>
    public string Unit { get; init; } = "";

    /// <summary>Grupo al que pertenece (Tanque, Bombeo, Calidad del agua...).</summary>
    public string Group { get; init; } = "";

    /// <summary>Formato numérico .NET para mostrar el valor (F0, F1, F2...).</summary>
    public string Format { get; init; } = "F1";

    public TagKind Kind { get; init; } = TagKind.Analog;

    /// <summary>Fondo de escala inferior (para barras/medidores).</summary>
    public double ScaleMin { get; init; }

    /// <summary>Fondo de escala superior.</summary>
    public double ScaleMax { get; init; } = 100;

    /// <summary>Límite inferior del rango normal (opcional).</summary>
    public double? NormalMin { get; init; }

    /// <summary>Límite superior del rango normal (opcional).</summary>
    public double? NormalMax { get; init; }

    /// <summary>Texto cuando el estado discreto está activo (1).</summary>
    public string? OnText { get; init; }

    /// <summary>Texto cuando el estado discreto está inactivo (0).</summary>
    public string? OffText { get; init; }

    /// <summary>Mostrar como tarjeta KPI en el panel central.</summary>
    public bool InKpi { get; init; }

    /// <summary>Mostrar en el panel de calidad del agua.</summary>
    public bool InQuality { get; init; }

    /// <summary>Disponible en el selector de tendencias.</summary>
    public bool InChart { get; init; } = true;

    /// <summary>Tópico MQTT de telemetría: aquascada/uci/{device}/{variable}.</summary>
    public string Topic => Scada.PlantTopics.Telemetry(Device, Variable);

    public bool HasNormalRange => Kind == TagKind.Analog && (NormalMin.HasValue || NormalMax.HasValue);

    /// <summary>Evalúa el valor numérico contra el rango normal.</summary>
    public TagStatus Evaluate(double value)
    {
        if (!HasNormalRange)
        {
            return TagStatus.Normal;
        }

        if (NormalMin.HasValue && value < NormalMin.Value)
        {
            return TagStatus.Warning;
        }

        if (NormalMax.HasValue && value > NormalMax.Value)
        {
            return TagStatus.Warning;
        }

        return TagStatus.Normal;
    }

    /// <summary>Formatea un valor numérico con el formato de la etiqueta.</summary>
    public string FormatValue(double value) => value.ToString(Format, CultureInfo.InvariantCulture);
}
