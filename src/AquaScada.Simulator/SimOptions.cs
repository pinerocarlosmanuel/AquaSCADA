using System.Globalization;

namespace AquaScada.Simulator;

/// <summary>Opciones de línea de comandos del simulador.</summary>
public sealed class SimOptions
{
    public string Host { get; private set; } = "localhost";
    public int Port { get; private set; } = 1883;
    public int IntervalMs { get; private set; } = 1000;
    public double Speed { get; private set; } = 60.0;
    public bool ShowHelp { get; private set; }
    public string? Error { get; private set; }

    public static SimOptions Parse(string[] args)
    {
        var o = new SimOptions();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;

            switch (arg)
            {
                case "-h":
                case "--help":
                    o.ShowHelp = true;
                    return o;
                case "--host":
                    o.Host = Next() ?? "";
                    break;
                case "--port":
                    if (!int.TryParse(Next(), out var port) || port is < 1 or > 65535)
                    {
                        o.Error = "El puerto debe ser un número entre 1 y 65535.";
                    }
                    else
                    {
                        o.Port = port;
                    }

                    break;
                case "--interval":
                    if (!int.TryParse(Next(), out var ms) || ms < 100)
                    {
                        o.Error = "--interval debe ser un número de milisegundos ≥ 100.";
                    }
                    else
                    {
                        o.IntervalMs = ms;
                    }

                    break;
                case "--speed":
                    if (!double.TryParse(Next(), NumberStyles.Float, CultureInfo.InvariantCulture, out var sp) || sp <= 0.01 || sp > 1000)
                    {
                        o.Error = "--speed debe ser un número mayor que 0 (p. ej. 1 = tiempo real, 60 = demo).";
                    }
                    else
                    {
                        o.Speed = sp;
                    }

                    break;
                default:
                    o.Error = $"Argumento desconocido: {arg}";
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(o.Host))
        {
            o.Error = "--host no puede estar vacío.";
        }

        return o;
    }

    public static void PrintHelp()
    {
        Console.WriteLine("""
            AquaSCADA · Simulador de la red de bombeo de agua de la UCI
            (Rincón 5 + Ariguanabo → tanque apoyado → estación de bombeo → campus)

            Uso:
              dotnet run --project src/AquaScada.Simulator -- [opciones]

            Opciones:
              --host <host>        Broker MQTT (por defecto: localhost)
              --port <puerto>      Puerto del broker (por defecto: 1883)
              --interval <ms>      Periodo de publicación en ms (por defecto: 1000)
              --speed <factor>     Aceleración del tiempo simulado (por defecto: 60; 1 = tiempo real,
                                   60 = 1 min simulado por segundo; día simulado en 24 min)
              -h, --help           Muestra esta ayuda

            Tópicos:
              Telemetría:  aquascada/uci/{dispositivo}/{variable}   {"value": 72.4, "unit": "%"}
              Comandos:    aquascada/uci/{dispositivo}/cmd          {"command": "start"}
                                                                     {"command": "set_level", "value": 85}
            Dispositivos: rincon5 · ariguanabo · tanque · bombeo · residencias · docencia ·
                          comedores · hospital · calidad

            Programa de bombeo al campus: 06:30–08:30 · 17:00–21:00 · 22:00–23:00
            Comandos: rincon5/bombeo → start · stop · auto | tanque → set_level | ariguanabo → start · stop
            """);
    }
}
