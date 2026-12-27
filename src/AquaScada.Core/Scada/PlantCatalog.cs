using AquaScada.Core.Models;

namespace AquaScada.Core.Scada;

/// <summary>
/// Catálogo de señales de la red de bombeo de la UCI: fuentes Rincón 5 y Ariguanabo,
/// tanque apoyado, estación de bombeo al campus, zonas de consumo y calidad del agua.
/// Las señales desconocidas que lleguen por MQTT se registran dinámicamente con <see cref="CreateDynamic"/>.
/// </summary>
public sealed class PlantCatalog
{
    public const string GroupFuentes = "Fuentes de abasto";
    public const string GroupTanque = "Tanque apoyado";
    public const string GroupBombeo = "Estación de bombeo";
    public const string GroupDistribucion = "Distribución al campus";
    public const string GroupCalidad = "Calidad del agua";
    public const string GroupOtros = "Otras señales";

    /// <summary>Catálogo por defecto de la red de bombeo UCI.</summary>
    public static PlantCatalog Default { get; } = new(CreateDefaultTags());

    public IReadOnlyList<TagDefinition> Tags { get; }
    public IReadOnlyDictionary<string, TagDefinition> ByTopic { get; }
    public IReadOnlyDictionary<string, TagDefinition> ById { get; }

    public PlantCatalog(IEnumerable<TagDefinition> tags)
    {
        Tags = tags.ToList();
        ByTopic = Tags.ToDictionary(t => t.Topic, StringComparer.Ordinal);
        ById = Tags.ToDictionary(t => t.Id, StringComparer.Ordinal);
    }

    public TagDefinition? FindByTopic(string topic) => ByTopic.GetValueOrDefault(topic);

    public TagDefinition? FindById(string id) => ById.GetValueOrDefault(id);

    /// <summary>Crea una definición genérica para una señal MQTT no catalogada.</summary>
    public static TagDefinition CreateDynamic(string device, string variable, string? unit) => new()
    {
        Id = $"{device}.{variable}",
        Device = device,
        Variable = variable,
        DisplayName = $"{device}/{variable}",
        ShortName = variable,
        Unit = unit ?? "",
        Group = GroupOtros,
        Format = "F2",
        Kind = TagKind.Analog,
        ScaleMin = 0,
        ScaleMax = 100,
        InKpi = false,
        InQuality = false,
        InChart = true,
    };

    private static IEnumerable<TagDefinition> CreateDefaultTags()
    {
        // ───────────── Fuente principal: pozo Rincón 5 ─────────────
        yield return new TagDefinition
        {
            Id = "rincon5.estado",
            Device = PlantDevices.Rincon5,
            Variable = PlantSignals.Estado,
            DisplayName = "Pozo Rincón 5",
            ShortName = "Rincón 5",
            Group = GroupFuentes,
            Kind = TagKind.Boolean,
            OnText = "EN MARCHA",
            OffText = "DETENIDO",
            InChart = false,
        };

        yield return new TagDefinition
        {
            Id = "rincon5.caudal",
            Device = PlantDevices.Rincon5,
            Variable = PlantSignals.Caudal,
            DisplayName = "Caudal de Rincón 5",
            ShortName = "Caudal Rincón 5",
            Unit = "m³/h",
            Group = GroupFuentes,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 360,
            NormalMax = 330,
            InChart = true,
        };

        yield return new TagDefinition
        {
            Id = "rincon5.corriente",
            Device = PlantDevices.Rincon5,
            Variable = PlantSignals.Corriente,
            DisplayName = "Corriente bomba Rincón 5",
            ShortName = "Corriente Rincón 5",
            Unit = "A",
            Group = GroupFuentes,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 180,
            NormalMax = 165,
            InChart = true,
        };

        // ───────────── Fuente alternativa: Ariguanabo ─────────────
        yield return new TagDefinition
        {
            Id = "ariguanabo.estado",
            Device = PlantDevices.Ariguanabo,
            Variable = PlantSignals.Estado,
            DisplayName = "Fuente alternativa Ariguanabo",
            ShortName = "Ariguanabo",
            Group = GroupFuentes,
            Kind = TagKind.Boolean,
            OnText = "EN MARCHA",
            OffText = "DETENIDA",
            InChart = false,
        };

        yield return new TagDefinition
        {
            Id = "ariguanabo.caudal",
            Device = PlantDevices.Ariguanabo,
            Variable = PlantSignals.Caudal,
            DisplayName = "Caudal de Ariguanabo",
            ShortName = "Caudal Ariguanabo",
            Unit = "m³/h",
            Group = GroupFuentes,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 240,
            NormalMax = 205,
            InChart = true,
        };

        yield return new TagDefinition
        {
            Id = "ariguanabo.corriente",
            Device = PlantDevices.Ariguanabo,
            Variable = PlantSignals.Corriente,
            DisplayName = "Corriente bomba Ariguanabo",
            ShortName = "Corriente Ariguanabo",
            Unit = "A",
            Group = GroupFuentes,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 130,
            NormalMax = 115,
            InChart = true,
        };

        // ───────────── Tanque apoyado (capacidad simulada: 3 000 m³) ─────────────
        yield return new TagDefinition
        {
            Id = "tanque.nivel",
            Device = PlantDevices.Tanque,
            Variable = PlantSignals.Nivel,
            DisplayName = "Nivel del tanque apoyado",
            ShortName = "Nivel del tanque",
            Unit = "%",
            Group = GroupTanque,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 100,
            NormalMin = 20,
            NormalMax = 95,
            InKpi = true,
        };

        yield return new TagDefinition
        {
            Id = "tanque.volumen",
            Device = PlantDevices.Tanque,
            Variable = PlantSignals.Volumen,
            DisplayName = "Volumen almacenado",
            ShortName = "Volumen en tanque",
            Unit = "m³",
            Group = GroupTanque,
            Format = "F0",
            ScaleMin = 0,
            ScaleMax = 3000,
            InKpi = true,
            InChart = true,
        };

        yield return new TagDefinition
        {
            Id = "tanque.setpoint",
            Device = PlantDevices.Tanque,
            Variable = PlantSignals.Setpoint,
            DisplayName = "Nivel objetivo de llenado",
            ShortName = "Objetivo",
            Unit = "%",
            Group = GroupTanque,
            Format = "F0",
            ScaleMin = 0,
            ScaleMax = 100,
            NormalMin = 40,
            NormalMax = 95,
            InChart = true,
        };

        // ───────────── Estación de bombeo al campus ─────────────
        yield return new TagDefinition
        {
            Id = "bombeo.estado",
            Device = PlantDevices.Bombeo,
            Variable = PlantSignals.Estado,
            DisplayName = "Estación de bombeo al campus",
            ShortName = "Bombeo campus",
            Group = GroupBombeo,
            Kind = TagKind.Boolean,
            OnText = "EN MARCHA",
            OffText = "DETENIDA",
            InChart = false,
        };

        yield return new TagDefinition
        {
            Id = "bombeo.caudal",
            Device = PlantDevices.Bombeo,
            Variable = PlantSignals.Caudal,
            DisplayName = "Caudal de bombeo al campus",
            ShortName = "Bombeo al campus",
            Unit = "m³/h",
            Group = GroupBombeo,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 520,
            NormalMax = 505,
            InKpi = true,
            InChart = true,
        };

        yield return new TagDefinition
        {
            Id = "bombeo.presion",
            Device = PlantDevices.Bombeo,
            Variable = PlantSignals.Presion,
            DisplayName = "Presión de red",
            ShortName = "Presión de red",
            Unit = "bar",
            Group = GroupBombeo,
            Format = "F2",
            ScaleMin = 0,
            ScaleMax = 4.5,
            InChart = true,
        };

        yield return new TagDefinition
        {
            Id = "bombeo.corriente",
            Device = PlantDevices.Bombeo,
            Variable = PlantSignals.Corriente,
            DisplayName = "Corriente estación de bombeo",
            ShortName = "Corriente bombeo",
            Unit = "A",
            Group = GroupBombeo,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 170,
            NormalMax = 155,
            InChart = true,
        };

        yield return new TagDefinition
        {
            Id = "bombeo.volumen_dia",
            Device = PlantDevices.Bombeo,
            Variable = PlantSignals.VolumenDia,
            DisplayName = "Bombeo acumulado del día",
            ShortName = "Bombeo del día",
            Unit = "m³",
            Group = GroupBombeo,
            Format = "F0",
            ScaleMin = 0,
            ScaleMax = 3500,
            InKpi = true,
            InChart = true,
        };

        // ───────────── Distribución al campus (caudales derivados) ─────────────
        yield return new TagDefinition
        {
            Id = "residencias.caudal",
            Device = PlantDevices.Residencias,
            Variable = PlantSignals.Caudal,
            DisplayName = "Residencias estudiantiles",
            ShortName = "Residencias",
            Unit = "m³/h",
            Group = GroupDistribucion,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 260,
            InChart = true,
        };

        yield return new TagDefinition
        {
            Id = "docencia.caudal",
            Device = PlantDevices.Docencia,
            Variable = PlantSignals.Caudal,
            DisplayName = "Área docente",
            ShortName = "Docencia",
            Unit = "m³/h",
            Group = GroupDistribucion,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 160,
            InChart = true,
        };

        yield return new TagDefinition
        {
            Id = "comedores.caudal",
            Device = PlantDevices.Comedores,
            Variable = PlantSignals.Caudal,
            DisplayName = "Comedores y servicios",
            ShortName = "Comedores",
            Unit = "m³/h",
            Group = GroupDistribucion,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 130,
            InChart = true,
        };

        yield return new TagDefinition
        {
            Id = "hospital.caudal",
            Device = PlantDevices.Hospital,
            Variable = PlantSignals.Caudal,
            DisplayName = "Hospital y policlínico",
            ShortName = "Hospital",
            Unit = "m³/h",
            Group = GroupDistribucion,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 80,
            InChart = true,
        };

        // ───────────── Calidad del agua ─────────────
        yield return new TagDefinition
        {
            Id = "calidad.ph",
            Device = PlantDevices.Calidad,
            Variable = PlantSignals.Ph,
            DisplayName = "pH del agua",
            ShortName = "pH",
            Unit = "",
            Group = GroupCalidad,
            Format = "F2",
            ScaleMin = 0,
            ScaleMax = 14,
            NormalMin = 6.5,
            NormalMax = 8.5,
            InQuality = true,
        };

        yield return new TagDefinition
        {
            Id = "calidad.turbidez",
            Device = PlantDevices.Calidad,
            Variable = PlantSignals.Turbidez,
            DisplayName = "Turbidez",
            ShortName = "Turbidez",
            Unit = "NTU",
            Group = GroupCalidad,
            Format = "F2",
            ScaleMin = 0,
            ScaleMax = 5,
            NormalMax = 1.0,
            InQuality = true,
        };

        yield return new TagDefinition
        {
            Id = "calidad.cloro",
            Device = PlantDevices.Calidad,
            Variable = PlantSignals.Cloro,
            DisplayName = "Cloro residual",
            ShortName = "Cloro",
            Unit = "mg/L",
            Group = GroupCalidad,
            Format = "F2",
            ScaleMin = 0,
            ScaleMax = 2.0,
            NormalMin = 0.2,
            NormalMax = 1.5,
            InQuality = true,
        };

        yield return new TagDefinition
        {
            Id = "calidad.temperatura",
            Device = PlantDevices.Calidad,
            Variable = PlantSignals.Temperatura,
            DisplayName = "Temperatura del agua",
            ShortName = "Temperatura",
            Unit = "°C",
            Group = GroupCalidad,
            Format = "F1",
            ScaleMin = 0,
            ScaleMax = 40,
            NormalMin = 10,
            NormalMax = 32,
            InQuality = true,
        };

        yield return new TagDefinition
        {
            Id = "calidad.conductividad",
            Device = PlantDevices.Calidad,
            Variable = PlantSignals.Conductividad,
            DisplayName = "Conductividad",
            ShortName = "Conductividad",
            Unit = "µS/cm",
            Group = GroupCalidad,
            Format = "F0",
            ScaleMin = 0,
            ScaleMax = 1000,
            NormalMin = 200,
            NormalMax = 800,
            InQuality = true,
        };
    }
}
