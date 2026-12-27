using System.Globalization;
using System.Text.Json;
using AquaScada.Core.Models;

namespace AquaScada.Core.Scada;

/// <summary>
/// Decodifica la telemetría MQTT. Formato esperado en aquascada/uci/{device}/{variable}:
/// <c>{"value": 72.4, "unit": "%"}</c>. También acepta un número plano ("72.4") por tolerancia.
/// </summary>
public static class TelemetryParser
{
    public static bool TryParse(string topic, string payload, out TelemetrySample? sample, out string error)
    {
        sample = null;
        error = "";

        if (!TrySplitTopic(topic, out var device, out var variable) || variable == "cmd")
        {
            error = "Tópico fuera del formato de telemetría.";
            return false;
        }

        var text = payload.Trim();
        if (text.Length == 0)
        {
            error = "Payload vacío.";
            return false;
        }

        if (text.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object ||
                    !root.TryGetProperty("value", out var valueElement) ||
                    valueElement.ValueKind != JsonValueKind.Number)
                {
                    error = "El JSON debe contener {\"value\": <número>}.";
                    return false;
                }

                var value = valueElement.GetDouble();
                string? unit = null;
                if (root.TryGetProperty("unit", out var unitElement) && unitElement.ValueKind == JsonValueKind.String)
                {
                    unit = unitElement.GetString();
                }

                sample = Build(topic, device, variable, value, unit);
                return true;
            }
            catch (JsonException)
            {
                error = "JSON inválido.";
                return false;
            }
        }

        // Tolerancia: payload numérico plano ("72.4").
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var plain))
        {
            sample = Build(topic, device, variable, plain, null);
            return true;
        }

        error = "Payload no reconocido (se esperaba JSON con \"value\" numérico).";
        return false;
    }

    /// <summary>Divide aquascada/uci/{device}/{variable} en sus dos últimas partes.</summary>
    public static bool TrySplitTopic(string topic, out string device, out string variable)
    {
        device = "";
        variable = "";
        var prefix = PlantTopics.Root + "/";
        if (!topic.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var parts = topic[prefix.Length..].Split('/');
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
        {
            return false;
        }

        device = parts[0];
        variable = parts[1];
        return true;
    }

    private static TelemetrySample Build(string topic, string device, string variable, double value, string? unit) =>
        new(topic, device, variable, value, string.IsNullOrWhiteSpace(unit) ? null : unit, DateTimeOffset.Now);
}

/// <summary>Codifica lecturas de telemetría para publicar por MQTT.</summary>
public static class TelemetryEncoder
{
    public static string Encode(double value, string? unit)
    {
        var rounded = Math.Round(value, 2, MidpointRounding.AwayFromZero);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("value", rounded);
            writer.WriteString("unit", unit ?? "");
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }
}

/// <summary>Codifica/decodifica comandos: {"command":"start"} o {"command":"set_level","value":80}.</summary>
public static class CommandCodec
{
    public static string Encode(string command, double? value = null)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("command", command);
            if (value.HasValue)
            {
                writer.WriteNumber("value", value.Value);
            }

            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    public static string Encode(DeviceCommand command) => Encode(command.Command, command.Value);

    public static bool TryDecode(string payload, out DeviceCommand? command)
    {
        command = null;
        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("command", out var cmdElement) ||
                cmdElement.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var name = cmdElement.GetString();
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            double? value = null;
            if (root.TryGetProperty("value", out var valueElement) && valueElement.ValueKind == JsonValueKind.Number)
            {
                value = valueElement.GetDouble();
            }

            command = new DeviceCommand(name!, value);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
