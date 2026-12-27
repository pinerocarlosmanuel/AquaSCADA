using AquaScada.App.Controls;
using AquaScada.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AquaScada.App.ViewModels;

/// <summary>Estado en tiempo real de una señal del SCADA para enlazar a la interfaz.</summary>
public sealed partial class TagViewModel : ObservableObject
{
    public TagDefinition Definition { get; }

    public string Id => Definition.Id;
    public string DisplayName => Definition.DisplayName;
    public string ShortName => string.IsNullOrEmpty(Definition.ShortName) ? Definition.DisplayName : Definition.ShortName;
    public string Unit => Definition.Unit;
    public bool IsAnalog => Definition.Kind == TagKind.Analog;
    public bool IsBoolean => Definition.Kind == TagKind.Boolean;

    public bool HasValue { get; private set; }
    public double Value { get; private set; }
    public DateTimeOffset Timestamp { get; private set; }
    public bool IsStale { get; private set; }
    public TagStatus Status { get; private set; } = TagStatus.Normal;

    /// <summary>Texto de rango normal para mostrar junto al valor.</summary>
    public string RangeText { get; }

    // ── Estados visuales (clases CSS semánticas) ──
    public bool StateOk => HasValue && !IsStale && Status == TagStatus.Normal;
    public bool StateWarn => HasValue && !IsStale && Status == TagStatus.Warning;
    public bool StateStale => HasValue && IsStale;
    public bool StateOff => !HasValue;

    public string DisplayValue => !HasValue
        ? "--"
        : IsBoolean
            ? (Value >= 0.5 ? Definition.OnText ?? "ON" : Definition.OffText ?? "OFF")
            : Definition.FormatValue(Value);

    public string StatusText => !HasValue
        ? "Sin datos"
        : IsStale
            ? "Desactualizado"
            : Status == TagStatus.Warning
                ? "Fuera de rango"
                : "Normal";

    /// <summary>Serie corta (últimos 60 s) para el sparkline de las tarjetas KPI.</summary>
    [ObservableProperty]
    private IReadOnlyList<TrendPoint> _sparkPoints = Array.Empty<TrendPoint>();

    public TagViewModel(TagDefinition definition)
    {
        Definition = definition;
        RangeText = BuildRangeText(definition);
    }

    /// <summary>Aplica una nueva lectura recibida por MQTT.</summary>
    public void Apply(TelemetrySample sample)
    {
        HasValue = true;
        Value = sample.Value;
        Timestamp = sample.Timestamp;
        IsStale = false;
        Status = Definition.Kind == TagKind.Analog ? Definition.Evaluate(sample.Value) : TagStatus.Normal;
        RaiseDerived();
    }

    /// <summary>Marca la señal como desactualizada si superó el tiempo límite sin datos.</summary>
    public bool MarkStaleIfNeeded(DateTimeOffset now, TimeSpan threshold)
    {
        if (!HasValue || IsStale || now - Timestamp <= threshold)
        {
            return false;
        }

        IsStale = true;
        RaiseDerived();
        return true;
    }

    private void RaiseDerived()
    {
        OnPropertyChanged(nameof(HasValue));
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(Timestamp));
        OnPropertyChanged(nameof(IsStale));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(StateOk));
        OnPropertyChanged(nameof(StateWarn));
        OnPropertyChanged(nameof(StateStale));
        OnPropertyChanged(nameof(StateOff));
        OnPropertyChanged(nameof(DisplayValue));
        OnPropertyChanged(nameof(StatusText));
    }

    private static string BuildRangeText(TagDefinition def)
    {
        if (!def.HasNormalRange)
        {
            return def.Group;
        }

        if (def.NormalMin.HasValue && def.NormalMax.HasValue)
        {
            return $"Normal {def.FormatValue(def.NormalMin.Value)} – {def.FormatValue(def.NormalMax.Value)} {def.Unit}".TrimEnd();
        }

        if (def.NormalMax.HasValue)
        {
            return $"Normal ≤ {def.FormatValue(def.NormalMax.Value)} {def.Unit}".TrimEnd();
        }

        return $"Normal ≥ {def.FormatValue(def.NormalMin!.Value)} {def.Unit}".TrimEnd();
    }

    /// <summary>El ComboBox usa ToString() para mostrar la opción seleccionada.</summary>
    public override string ToString() => DisplayName;
}
