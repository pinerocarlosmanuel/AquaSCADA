namespace AquaScada.Core.Scada;

/// <summary>Convención de tópicos MQTT de la red de bombeo de la UCI.</summary>
public static class PlantTopics
{
    /// <summary>Raíz de todos los tópicos de la red de bombeo UCI.</summary>
    public const string Root = "aquascada/uci";

    /// <summary>aquascada/uci/{device}/{variable} — telemetría publicada por los dispositivos.</summary>
    public static string Telemetry(string device, string variable) => $"{Root}/{device}/{variable}";

    /// <summary>aquascada/uci/{device}/cmd — comandos enviados hacia los dispositivos.</summary>
    public static string Command(string device) => $"{Root}/{device}/cmd";

    /// <summary>Filtro de suscripción para recibir toda la telemetría.</summary>
    public const string AllTelemetry = Root + "/#";

    /// <summary>Filtro de comandos (lo usan los dispositivos/simulador).</summary>
    public const string AllCommands = Root + "/+/cmd";

    /// <summary>Extrae el dispositivo de un tópico de comando. Devuelve null si no coincide.</summary>
    public static string? ParseCommandDevice(string topic)
    {
        if (!topic.StartsWith(Root + "/", StringComparison.Ordinal) || !topic.EndsWith("/cmd", StringComparison.Ordinal))
        {
            return null;
        }

        var middle = topic[(Root.Length + 1)..^"/cmd".Length];
        return middle.Length == 0 || middle.Contains('/') ? null : middle;
    }
}

/// <summary>Dispositivos de la red de abastecimiento y bombeo de la UCI.</summary>
public static class PlantDevices
{
    /// <summary>Pozo Rincón 5: fuente principal (bomba sumergible tipo bala).</summary>
    public const string Rincon5 = "rincon5";

    /// <summary>Fuente alternativa de Ariguanabo (respaldo manual).</summary>
    public const string Ariguanabo = "ariguanabo";

    /// <summary>Tanque apoyado de la UCI (reserva antes del bombeo al campus).</summary>
    public const string Tanque = "tanque";

    /// <summary>Estación de bombeo que impulsa el agua del tanque hacia el campus.</summary>
    public const string Bombeo = "bombeo";

    // Zonas de consumo del campus (caudales derivados del bombeo)
    public const string Residencias = "residencias";
    public const string Docencia = "docencia";
    public const string Comedores = "comedores";
    public const string Hospital = "hospital";

    /// <summary>Calidad del agua (cloración / analizador en línea).</summary>
    public const string Calidad = "calidad";
}

/// <summary>Variables de telemetría y comandos utilizados por la red UCI.</summary>
public static class PlantSignals
{
    // Variables de telemetría
    public const string Nivel = "nivel";
    public const string Volumen = "volumen";
    public const string VolumenDia = "volumen_dia";
    public const string Setpoint = "setpoint";
    public const string Estado = "estado";
    public const string Caudal = "caudal";
    public const string Corriente = "corriente";
    public const string Presion = "presion";
    public const string Ph = "ph";
    public const string Turbidez = "turbidez";
    public const string Cloro = "cloro";
    public const string Temperatura = "temperatura";
    public const string Conductividad = "conductividad";

    // Comandos
    public const string Start = "start";
    public const string Stop = "stop";
    public const string Auto = "auto";
    public const string SetLevel = "set_level";
}
