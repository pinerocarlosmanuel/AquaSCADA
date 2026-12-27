using AquaScada.Core.Models;
using AquaScada.Core.Scada;
using Xunit;

namespace AquaScada.Core.Tests;

public class TelemetryParserTests
{
    [Fact]
    public void Parse_JsonConUnidad_DevuelveMuestra()
    {
        var ok = TelemetryParser.TryParse("aquascada/uci/tanque/nivel", "{\"value\": 72.4, \"unit\": \"%\"}", out var s, out _);

        Assert.True(ok);
        Assert.NotNull(s);
        Assert.Equal("tanque", s!.Device);
        Assert.Equal("nivel", s.Variable);
        Assert.Equal(72.4, s.Value, 3);
        Assert.Equal("%", s.Unit);
    }

    [Fact]
    public void Parse_JsonSinUnidad_UnidadNull()
    {
        var ok = TelemetryParser.TryParse("aquascada/uci/calidad/ph", "{\"value\":7.2}", out var s, out _);

        Assert.True(ok);
        Assert.Equal(7.2, s!.Value, 3);
        Assert.Null(s.Unit);
    }

    [Fact]
    public void Parse_NumeroPlano_EsTolerado()
    {
        var ok = TelemetryParser.TryParse("aquascada/uci/tanque/nivel", " 81.5 ", out var s, out _);

        Assert.True(ok);
        Assert.Equal(81.5, s!.Value, 3);
    }

    [Theory]
    [InlineData("aquascada/uci/tanque/nivel", "")]
    [InlineData("aquascada/uci/tanque/nivel", "hola")]
    [InlineData("aquascada/uci/tanque/nivel", "{\"valor\": 10}")]
    [InlineData("aquascada/uci/tanque/nivel", "{\"value\": \"alto\"}")]
    [InlineData("aquascada/uci/tanque/nivel", "{roto")]
    [InlineData("aquascada/uci/tanque/cmd", "{\"value\": 1}")]
    [InlineData("otro/topico", "{\"value\": 1}")]
    [InlineData("aquascada/uci/tanque", "{\"value\": 1}")]
    [InlineData("aquascada/uci/a/b/c", "{\"value\": 1}")]
    public void Parse_PayloadInvalido_DevuelveFalse(string topic, string payload)
    {
        var ok = TelemetryParser.TryParse(topic, payload, out var s, out var error);

        Assert.False(ok);
        Assert.Null(s);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Encode_RoundTrip()
    {
        var payload = TelemetryEncoder.Encode(72.456, "%");
        var ok = TelemetryParser.TryParse("aquascada/uci/tanque/nivel", payload, out var s, out _);

        Assert.True(ok);
        Assert.Equal(72.46, s!.Value, 3);
        Assert.Equal("%", s.Unit);
    }

    [Fact]
    public void Encode_UnidadVacia_SeConvierteEnNullAlParsear()
    {
        var payload = TelemetryEncoder.Encode(1, null);
        TelemetryParser.TryParse("aquascada/uci/bombeo/estado", payload, out var s, out _);
        Assert.Null(s!.Unit);
    }
}

public class CommandCodecTests
{
    [Fact]
    public void Encode_Start_SinValor()
    {
        Assert.Equal("{\"command\":\"start\"}", CommandCodec.Encode("start"));
    }

    [Fact]
    public void Encode_SetLevel_ConValor()
    {
        Assert.Equal("{\"command\":\"set_level\",\"value\":80}", CommandCodec.Encode("set_level", 80));
    }

    [Fact]
    public void Encode_Auto_SinValor()
    {
        Assert.Equal("{\"command\":\"auto\"}", CommandCodec.Encode("auto"));
    }

    [Theory]
    [InlineData("{\"command\":\"start\"}", "start", null)]
    [InlineData("{\"command\":\"set_level\",\"value\":85}", "set_level", 85.0)]
    [InlineData("{\"command\":\"auto\"}", "auto", null)]
    [InlineData("{\"command\":\"open\",\"value\":\"ignorado\"}", "open", null)]
    public void Decode_Valido(string payload, string expectedCommand, double? expectedValue)
    {
        Assert.True(CommandCodec.TryDecode(payload, out var cmd));
        Assert.Equal(expectedCommand, cmd!.Command);
        Assert.Equal(expectedValue, cmd.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("start")]
    [InlineData("{\"value\":1}")]
    [InlineData("{\"command\":\"\"}")]
    [InlineData("{\"command\":5}")]
    public void Decode_Invalido(string payload)
    {
        Assert.False(CommandCodec.TryDecode(payload, out var cmd));
        Assert.Null(cmd);
    }
}

public class PlantTopicsTests
{
    [Fact]
    public void Topics_SeConstruyenCorrectamente()
    {
        Assert.Equal("aquascada/uci/tanque/nivel", PlantTopics.Telemetry("tanque", "nivel"));
        Assert.Equal("aquascada/uci/rincon5/cmd", PlantTopics.Command("rincon5"));
        Assert.Equal("aquascada/uci/#", PlantTopics.AllTelemetry);
        Assert.Equal("aquascada/uci/+/cmd", PlantTopics.AllCommands);
    }

    [Theory]
    [InlineData("aquascada/uci/bombeo/cmd", "bombeo")]
    [InlineData("aquascada/uci/tanque/cmd", "tanque")]
    [InlineData("aquascada/uci/rincon5/cmd", "rincon5")]
    public void ParseCommandDevice_Valido(string topic, string expected)
    {
        Assert.Equal(expected, PlantTopics.ParseCommandDevice(topic));
    }

    [Theory]
    [InlineData("aquascada/uci/tanque/nivel")]
    [InlineData("aquascada/uci/tanque/cmd/x")]
    [InlineData("aquascada/uci//cmd")]
    [InlineData("aquascada/otra/tanque/cmd")]
    [InlineData("aquascada/planta/tanque/cmd")]
    [InlineData("aquascada/uci/tanque/cmd2")]
    public void ParseCommandDevice_Invalido(string topic)
    {
        Assert.Null(PlantTopics.ParseCommandDevice(topic));
    }
}

public class TagHistoryTests
{
    [Fact]
    public void BufferCircular_ConservaUltimosEnOrden()
    {
        var h = new TagHistory(3);
        var t0 = DateTimeOffset.Now;
        for (var i = 0; i < 5; i++)
        {
            h.Add(new TagSample(t0.AddSeconds(i), i));
        }

        var snap = h.Snapshot();
        Assert.Equal(3, h.Count);
        Assert.Equal(new[] { 2.0, 3.0, 4.0 }, snap.Select(s => s.Value).ToArray());
    }

    [Fact]
    public void SnapshotSince_FiltraPorTiempo()
    {
        var h = new TagHistory(10);
        var t0 = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        for (var i = 0; i < 5; i++)
        {
            h.Add(new TagSample(t0.AddSeconds(i * 10), i));
        }

        var snap = h.SnapshotSince(t0.AddSeconds(20));
        Assert.Equal(new[] { 2.0, 3.0, 4.0 }, snap.Select(s => s.Value).ToArray());
    }

    [Fact]
    public void BufferVacio_DevuelveArregloVacio()
    {
        var h = new TagHistory();
        Assert.Empty(h.Snapshot());
        Assert.Empty(h.SnapshotSince(DateTimeOffset.MinValue));
    }
}

public class PlantCatalogTests
{
    private readonly PlantCatalog _catalog = PlantCatalog.Default;

    [Fact]
    public void CatalogoPorDefecto_TieneLasSenalesEsperadas()
    {
        var ids = _catalog.Tags.Select(t => t.Id).ToArray();

        Assert.Equal(23, ids.Length);
        Assert.Contains("rincon5.estado", ids);
        Assert.Contains("rincon5.caudal", ids);
        Assert.Contains("ariguanabo.estado", ids);
        Assert.Contains("ariguanabo.caudal", ids);
        Assert.Contains("tanque.nivel", ids);
        Assert.Contains("tanque.volumen", ids);
        Assert.Contains("tanque.setpoint", ids);
        Assert.Contains("bombeo.estado", ids);
        Assert.Contains("bombeo.presion", ids);
        Assert.Contains("bombeo.volumen_dia", ids);
        Assert.Contains("residencias.caudal", ids);
        Assert.Contains("docencia.caudal", ids);
        Assert.Contains("comedores.caudal", ids);
        Assert.Contains("hospital.caudal", ids);
        Assert.Contains("calidad.ph", ids);
        Assert.Contains("calidad.turbidez", ids);
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    [Fact]
    public void CatalogoPorDefecto_TodasLasDefinicionesSonLocalizablesPorTopico()
    {
        foreach (var tag in _catalog.Tags)
        {
            Assert.Same(tag, _catalog.FindByTopic(tag.Topic));
            Assert.Same(tag, _catalog.FindById(tag.Id));
            Assert.StartsWith("aquascada/uci/", tag.Topic);
        }
    }

    [Fact]
    public void Evaluar_RangosNormales()
    {
        var ph = _catalog.FindById("calidad.ph")!;

        Assert.Equal(TagStatus.Normal, ph.Evaluate(7.2));
        Assert.Equal(TagStatus.Normal, ph.Evaluate(6.5));
        Assert.Equal(TagStatus.Warning, ph.Evaluate(6.4));
        Assert.Equal(TagStatus.Warning, ph.Evaluate(8.6));
    }

    [Fact]
    public void Evaluar_SinRangoNormal_EsNormal()
    {
        var volumen = _catalog.FindById("tanque.volumen")!;
        Assert.False(volumen.HasNormalRange);
        Assert.Equal(TagStatus.Normal, volumen.Evaluate(99999));
    }

    [Fact]
    public void Evaluar_NivelBajoOAlto_EsAdvertencia()
    {
        var nivel = _catalog.FindById("tanque.nivel")!;
        Assert.Equal(TagStatus.Normal, nivel.Evaluate(50));
        Assert.Equal(TagStatus.Warning, nivel.Evaluate(10));
        Assert.Equal(TagStatus.Warning, nivel.Evaluate(97));
    }

    [Fact]
    public void SenalesKpiYCalidad_EstanDefinidas()
    {
        Assert.Equal(4, _catalog.Tags.Count(t => t.InKpi));
        Assert.Equal(5, _catalog.Tags.Count(t => t.InQuality));
        Assert.All(_catalog.Tags.Where(t => t.InKpi || t.InQuality), t => Assert.Equal(TagKind.Analog, t.Kind));
        Assert.All(_catalog.Tags.Where(t => t.Kind == TagKind.Analog), t => Assert.True(t.ScaleMax > t.ScaleMin));
    }

    [Fact]
    public void CreateDynamic_ConstruyeDefinicionGenerica()
    {
        var def = PlantCatalog.CreateDynamic("sensor_x", "humedad", "%");

        Assert.Equal("sensor_x.humedad", def.Id);
        Assert.Equal("aquascada/uci/sensor_x/humedad", def.Topic);
        Assert.Equal("%", def.Unit);
        Assert.Equal(PlantCatalog.GroupOtros, def.Group);
        Assert.True(def.InChart);
        Assert.False(def.InKpi);
    }
}
