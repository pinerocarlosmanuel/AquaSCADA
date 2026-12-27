using System.Globalization;
using AquaScada.Core.Scada;

namespace AquaScada.Simulator;

/// <summary>Resultado de aplicar un comando a la red simulada.</summary>
public sealed record CommandResult(bool Accepted, string Message);

/// <summary>Lectura de telemetría lista para publicar en MQTT.</summary>
public readonly record struct TelemetryPoint(string Device, string Variable, double Value, string Unit);

/// <summary>
/// Modelo físico y operativo simplificado de la red de bombeo de agua de la UCI:
/// pozo Rincón 5 (fuente principal, llenado automático), fuente alternativa Ariguanabo
/// (respaldo manual), tanque apoyado de 3 000 m³, estación de bombeo al campus con
/// programa horario, reparto por zonas y calidad del agua.
/// Es determinista salvo por el ruido (semilla configurable), por lo que es testeable.
/// </summary>
public sealed class PlantaSimulada
{
    // ───────────── Parámetros de ingeniería (supuestos de simulación) ─────────────
    public const double CapacidadM3 = 3000;
    public const double CaudalRincon5Nominal = 300;      // m³/h
    public const double CaudalAriguanaboNominal = 180;   // m³/h
    public const double CaudalBombeoNominal = 460;       // m³/h → 7 h/día ≈ 3 220 m³/día
    public const double NivelMaxSeguro = 97;             // % — protección contra rebose
    public const double NivelMinArranqueBombeo = 15;     // % — no se arranca el bombeo por debajo
    public const double NivelMinSeguro = 8;              // % — paro por protección de marcha en seco
    public const double SetpointMin = 40;
    public const double SetpointMax = 95;
    public const double SetpointDefault = 85;
    public const double HisteresisLlenado = 5;           // % — arranque en objetivo − 5 %
    public const double RepartoResidencias = 0.45;
    public const double RepartoDocencia = 0.25;
    public const double RepartoComedores = 0.20;
    public const double RepartoHospital = 0.10;

    /// <summary>Ventanas horarias de bombeo hacia el campus (hora simulada).</summary>
    public static readonly IReadOnlyList<(TimeSpan Inicio, TimeSpan Fin)> VentanasBombeo =
    [
        (TimeSpan.FromHours(6.5), TimeSpan.FromHours(8.5)),   // 06:30–08:30
        (TimeSpan.FromHours(17), TimeSpan.FromHours(21)),     // 17:00–21:00
        (TimeSpan.FromHours(22), TimeSpan.FromHours(23)),     // 22:00–23:00
    ];

    /// <summary>Hora simulada de arranque por defecto: 16:40 (la ventana de las 17:00 llega pronto).</summary>
    public static readonly TimeSpan HoraInicialPorDefecto = new(16, 40, 0);

    private readonly Random _rng;
    private double _volumenM3;
    private double _segundosDia;      // hora simulada del día [0, 86400)
    private double _tiempoTotalSeg;   // tiempo simulado desde el arranque
    private double _volumenDia;       // m³ bombeados al campus en el día simulado
    private bool _bombeoBloqueadoEnVentana;

    private double _noiseRincon5, _noiseAriguanabo, _noiseBombeo, _noisePresion;
    private double _noiseCorrRincon5, _noiseCorrAriguanabo, _noiseCorrBombeo;
    private double _noisePh, _noiseTurbidez, _noiseCloro, _noiseTemperatura, _noiseConductividad;

    /// <summary>Avisos generados por la lógica de la red (automatismos, protecciones).</summary>
    public event Action<string>? Notice;

    /// <summary>Factor de aceleración del tiempo simulado (1 = tiempo real, 60 = demo).</summary>
    public double SpeedFactor { get; }

    // ───────────── Estado del tanque y reloj ─────────────
    public TimeSpan HoraSimulada => TimeSpan.FromSeconds(_segundosDia);
    public double Nivel => _volumenM3 / CapacidadM3 * 100.0;
    public double VolumenM3 => _volumenM3;
    public double Volumen => Math.Round(_volumenM3, 0);
    public double VolumenDia => Math.Round(_volumenDia, 1);
    public double SetpointNivel { get; private set; } = SetpointDefault;

    // ───────────── Automatismos y estados ─────────────
    public bool AutoRincon5 { get; private set; } = true;
    public bool AutoBombeo { get; private set; } = true;

    public bool Rincon5On { get; private set; }
    public bool AriguanaboOn { get; private set; }
    public bool BombeoOn { get; private set; }

    // ───────────── Salidas calculadas ─────────────
    public double CaudalRincon5 { get; private set; }
    public double CorrienteRincon5 { get; private set; }
    public double CaudalAriguanabo { get; private set; }
    public double CorrienteAriguanabo { get; private set; }
    public double CaudalBombeo { get; private set; }
    public double Presion { get; private set; }
    public double CorrienteBombeo { get; private set; }
    public double CaudalResidencias { get; private set; }
    public double CaudalDocencia { get; private set; }
    public double CaudalComedores { get; private set; }
    public double CaudalHospital { get; private set; }

    // ───────────── Calidad del agua ─────────────
    public double Ph { get; private set; }
    public double Turbidez { get; private set; }
    public double Cloro { get; private set; }
    public double Temperatura { get; private set; }
    public double Conductividad { get; private set; }

    public PlantaSimulada(
        double speedFactor = 60.0,
        int seed = 2026,
        double nivelInicial = 76.0,
        TimeSpan? horaInicial = null)
    {
        if (speedFactor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(speedFactor));
        }

        var hora = horaInicial ?? HoraInicialPorDefecto;
        if (hora < TimeSpan.Zero || hora >= TimeSpan.FromDays(1))
        {
            throw new ArgumentOutOfRangeException(nameof(horaInicial), "La hora inicial debe estar entre 00:00 y 24:00.");
        }

        SpeedFactor = speedFactor;
        _rng = new Random(seed);
        _segundosDia = hora.TotalSeconds;
        _volumenM3 = Math.Clamp(nivelInicial, 0.0, 100.0) / 100.0 * CapacidadM3;
        _volumenDia = EstimarVolumenDiaInicial(hora);

        EvaluateAutoFill();
        EvaluateAutoBombeo();
        UpdateOutputs();
        UpdateQuality();
    }

    /// <summary>Indica si una hora del día cae dentro de alguna ventana de bombeo al campus.</summary>
    public static bool EsVentanaBombeo(TimeSpan hora)
    {
        var s = hora.TotalSeconds;
        foreach (var (inicio, fin) in VentanasBombeo)
        {
            if (s >= inicio.TotalSeconds && s < fin.TotalSeconds)
            {
                return true;
            }
        }

        return false;
    }

    public bool EnVentanaBombeo => EsVentanaBombeo(HoraSimulada);

    /// <summary>Avanza la simulación <paramref name="dtSeconds"/> segundos reales.</summary>
    public void Step(double dtSeconds)
    {
        if (dtSeconds <= 0)
        {
            return;
        }

        UpdateNoise();
        var restante = dtSeconds * SpeedFactor; // segundos simulados
        const double maxChunk = 15.0;           // resolución interna en segundos simulados
        while (restante > 1e-9)
        {
            var chunk = Math.Min(restante, maxChunk);
            StepChunk(chunk);
            restante -= chunk;
        }

        UpdateOutputs();
        UpdateQuality();
    }

    private void StepChunk(double chunkSimSeg)
    {
        ApplyProtections();
        EvaluateAutoFill();
        EvaluateAutoBombeo();

        var dtHoras = chunkSimSeg / 3600.0;
        var qIn = (Rincon5On ? CaudalRincon5Nominal : 0.0) + (AriguanaboOn ? CaudalAriguanaboNominal : 0.0);
        var qOut = BombeoOn ? CaudalBombeoNominal : 0.0;
        _volumenM3 = Math.Clamp(_volumenM3 + (qIn - qOut) * dtHoras, 0.0, CapacidadM3);

        AvanzarReloj(chunkSimSeg, qOut);
        _tiempoTotalSeg += chunkSimSeg;

        ApplyProtections();
    }

    private void AvanzarReloj(double chunkSimSeg, double qOut)
    {
        var segHastaMedianoche = 86400.0 - _segundosDia;
        if (chunkSimSeg >= segHastaMedianoche)
        {
            // El tramo cruza la medianoche: el acumulado diario se reinicia.
            var post = chunkSimSeg - segHastaMedianoche;
            _volumenDia = 0.0;
            _volumenDia += qOut * (post / 3600.0);
            _segundosDia = post;
        }
        else
        {
            _segundosDia += chunkSimSeg;
            if (_segundosDia >= 86400.0)
            {
                _segundosDia -= 86400.0;
            }

            _volumenDia += qOut * (chunkSimSeg / 3600.0);
        }
    }

    /// <summary>Protecciones por nivel: rebose del tanque y marcha en seco del bombeo al campus.</summary>
    private void ApplyProtections()
    {
        if (Nivel >= NivelMaxSeguro)
        {
            var detenidas = new List<string>(2);
            if (Rincon5On)
            {
                Rincon5On = false;
                detenidas.Add("Rincón 5");
            }

            if (AriguanaboOn)
            {
                AriguanaboOn = false;
                detenidas.Add("Ariguanabo");
            }

            if (detenidas.Count > 0)
            {
                Notice?.Invoke(
                    $"Protección por nivel máximo ({Nivel:F1}% ≥ {NivelMaxSeguro:F0}%): se detiene {string.Join(" y ", detenidas)} para evitar rebose.");
            }
        }

        if (BombeoOn && Nivel <= NivelMinSeguro)
        {
            BombeoOn = false;
            if (AutoBombeo && EnVentanaBombeo)
            {
                _bombeoBloqueadoEnVentana = true;
                Notice?.Invoke(
                    $"Protección por nivel mínimo ({Nivel:F1}% ≤ {NivelMinSeguro:F0}%): bombeo al campus detenido; el programa se reanudará en la próxima ventana.");
            }
            else
            {
                Notice?.Invoke(
                    $"Protección por nivel mínimo ({Nivel:F1}% ≤ {NivelMinSeguro:F0}%): bombeo al campus detenido (riesgo de marcha en seco).");
            }
        }
    }

    /// <summary>Llenado automático del tanque desde Rincón 5 con histéresis.</summary>
    private void EvaluateAutoFill()
    {
        if (!AutoRincon5)
        {
            return;
        }

        var nivel = Nivel;
        if (!Rincon5On && nivel <= SetpointNivel - HisteresisLlenado)
        {
            Rincon5On = true;
            Notice?.Invoke(
                $"Llenado automático: pozo Rincón 5 EN MARCHA (nivel {nivel:F1}% ≤ objetivo {SetpointNivel:F0}% − {HisteresisLlenado:F0}%).");
        }
        else if (Rincon5On && nivel >= SetpointNivel)
        {
            Rincon5On = false;
            Notice?.Invoke($"Llenado automático: objetivo {SetpointNivel:F0}% alcanzado, pozo Rincón 5 DETENIDO.");
        }
    }

    /// <summary>Programa horario de bombeo hacia el campus (con bloqueo tras protección de nivel bajo).</summary>
    private void EvaluateAutoBombeo()
    {
        if (!EnVentanaBombeo)
        {
            _bombeoBloqueadoEnVentana = false;
            if (AutoBombeo && BombeoOn)
            {
                BombeoOn = false;
                Notice?.Invoke("Programa de bombeo: fuera de la ventana horaria, estación de bombeo DETENIDA.");
            }

            return;
        }

        if (!AutoBombeo || _bombeoBloqueadoEnVentana)
        {
            return;
        }

        var nivel = Nivel;
        if (!BombeoOn && nivel > NivelMinArranqueBombeo)
        {
            BombeoOn = true;
            Notice?.Invoke($"Programa de bombeo: ventana horaria iniciada, estación EN MARCHA (nivel {nivel:F1}%).");
        }
    }

    /// <summary>Aplica un comando recibido por MQTT (start/stop/auto/set_level).</summary>
    public CommandResult ApplyCommand(string device, string command, double? value)
    {
        switch (device)
        {
            case PlantDevices.Tanque when command == PlantSignals.SetLevel:
                if (value is null || double.IsNaN(value.Value) || double.IsInfinity(value.Value))
                {
                    return new CommandResult(false, "set_level requiere el campo numérico \"value\".");
                }

                var setpoint = Math.Clamp(value.Value, SetpointMin, SetpointMax);
                SetpointNivel = setpoint;
                AutoRincon5 = true;
                EvaluateAutoFill();
                UpdateOutputs();
                var nota = Math.Abs(setpoint - value.Value) > 0.01
                    ? $" (ajustado al rango permitido {SetpointMin:F0}–{SetpointMax:F0}%)"
                    : "";
                return new CommandResult(
                    true,
                    $"Nivel objetivo = {setpoint:F0}%{nota}. Llenado automático de Rincón 5 {(Rincon5On ? "EN MARCHA" : "en espera")}.");

            case PlantDevices.Rincon5 when command == PlantSignals.Start:
                if (Nivel >= NivelMaxSeguro)
                {
                    return new CommandResult(false, $"Rechazado: nivel {Nivel:F1}% ≥ {NivelMaxSeguro:F0}% (protección contra rebose).");
                }

                AutoRincon5 = false;
                Rincon5On = true;
                UpdateOutputs();
                return new CommandResult(true, "Pozo Rincón 5 EN MARCHA (control manual; llenado automático desactivado).");

            case PlantDevices.Rincon5 when command == PlantSignals.Stop:
                AutoRincon5 = false;
                Rincon5On = false;
                UpdateOutputs();
                return new CommandResult(true, "Pozo Rincón 5 DETENIDO (control manual).");

            case PlantDevices.Rincon5 when command == PlantSignals.Auto:
                AutoRincon5 = true;
                EvaluateAutoFill();
                UpdateOutputs();
                return new CommandResult(
                    true,
                    $"Llenado automático de Rincón 5 ACTIVADO: objetivo {SetpointNivel:F0}%, pozo {(Rincon5On ? "EN MARCHA" : "en espera")}.");

            case PlantDevices.Ariguanabo when command == PlantSignals.Start:
                if (Nivel >= NivelMaxSeguro)
                {
                    return new CommandResult(false, $"Rechazado: nivel {Nivel:F1}% ≥ {NivelMaxSeguro:F0}% (protección contra rebose).");
                }

                AriguanaboOn = true;
                UpdateOutputs();
                return new CommandResult(true, "Fuente alternativa Ariguanabo EN MARCHA (respaldo manual).");

            case PlantDevices.Ariguanabo when command == PlantSignals.Stop:
                AriguanaboOn = false;
                UpdateOutputs();
                return new CommandResult(true, "Fuente alternativa Ariguanabo DETENIDA.");

            case PlantDevices.Ariguanabo when command == PlantSignals.Auto:
                return new CommandResult(false, "La fuente alternativa Ariguanabo es de respaldo manual: no admite el comando auto.");

            case PlantDevices.Bombeo when command == PlantSignals.Start:
                if (Nivel <= NivelMinArranqueBombeo)
                {
                    return new CommandResult(false, $"Rechazado: nivel {Nivel:F1}% ≤ {NivelMinArranqueBombeo:F0}% (protección contra marcha en seco).");
                }

                AutoBombeo = false;
                _bombeoBloqueadoEnVentana = false;
                BombeoOn = true;
                UpdateOutputs();
                return new CommandResult(true, "Estación de bombeo al campus EN MARCHA (control manual).");

            case PlantDevices.Bombeo when command == PlantSignals.Stop:
                AutoBombeo = false;
                BombeoOn = false;
                UpdateOutputs();
                return new CommandResult(true, "Estación de bombeo al campus DETENIDA (control manual).");

            case PlantDevices.Bombeo when command == PlantSignals.Auto:
                AutoBombeo = true;
                _bombeoBloqueadoEnVentana = false;
                EvaluateAutoBombeo();
                UpdateOutputs();
                return new CommandResult(
                    true,
                    $"Programa de bombeo automático REACTIVADO: {(EnVentanaBombeo ? "ventana activa" : "fuera de ventana")}, estación {(BombeoOn ? "EN MARCHA" : "DETENIDA")}.");

            default:
                return new CommandResult(false, $"Comando desconocido: {device}/{command}.");
        }
    }

    /// <summary>Instantánea de telemetría para publicar en MQTT (estados como 0/1).</summary>
    public IEnumerable<TelemetryPoint> Snapshot(bool includeQuality)
    {
        yield return new(PlantDevices.Rincon5, PlantSignals.Estado, Rincon5On ? 1 : 0, "");
        yield return new(PlantDevices.Rincon5, PlantSignals.Caudal, CaudalRincon5, "m³/h");
        yield return new(PlantDevices.Rincon5, PlantSignals.Corriente, CorrienteRincon5, "A");

        yield return new(PlantDevices.Ariguanabo, PlantSignals.Estado, AriguanaboOn ? 1 : 0, "");
        yield return new(PlantDevices.Ariguanabo, PlantSignals.Caudal, CaudalAriguanabo, "m³/h");
        yield return new(PlantDevices.Ariguanabo, PlantSignals.Corriente, CorrienteAriguanabo, "A");

        yield return new(PlantDevices.Tanque, PlantSignals.Nivel, Math.Round(Nivel, 1), "%");
        yield return new(PlantDevices.Tanque, PlantSignals.Volumen, Volumen, "m³");
        yield return new(PlantDevices.Tanque, PlantSignals.Setpoint, SetpointNivel, "%");

        yield return new(PlantDevices.Bombeo, PlantSignals.Estado, BombeoOn ? 1 : 0, "");
        yield return new(PlantDevices.Bombeo, PlantSignals.Caudal, CaudalBombeo, "m³/h");
        yield return new(PlantDevices.Bombeo, PlantSignals.Presion, Presion, "bar");
        yield return new(PlantDevices.Bombeo, PlantSignals.Corriente, CorrienteBombeo, "A");
        yield return new(PlantDevices.Bombeo, PlantSignals.VolumenDia, VolumenDia, "m³");

        yield return new(PlantDevices.Residencias, PlantSignals.Caudal, CaudalResidencias, "m³/h");
        yield return new(PlantDevices.Docencia, PlantSignals.Caudal, CaudalDocencia, "m³/h");
        yield return new(PlantDevices.Comedores, PlantSignals.Caudal, CaudalComedores, "m³/h");
        yield return new(PlantDevices.Hospital, PlantSignals.Caudal, CaudalHospital, "m³/h");

        if (!includeQuality)
        {
            yield break;
        }

        yield return new(PlantDevices.Calidad, PlantSignals.Ph, Ph, "");
        yield return new(PlantDevices.Calidad, PlantSignals.Turbidez, Turbidez, "NTU");
        yield return new(PlantDevices.Calidad, PlantSignals.Cloro, Cloro, "mg/L");
        yield return new(PlantDevices.Calidad, PlantSignals.Temperatura, Temperatura, "°C");
        yield return new(PlantDevices.Calidad, PlantSignals.Conductividad, Conductividad, "µS/cm");
    }

    private static double EstimarVolumenDiaInicial(TimeSpan hora)
    {
        var s = hora.TotalSeconds;
        var total = 0.0;
        foreach (var (inicio, fin) in VentanasBombeo)
        {
            if (s >= fin.TotalSeconds)
            {
                total += CaudalBombeoNominal * (fin - inicio).TotalHours;
            }
            else if (s > inicio.TotalSeconds)
            {
                total += CaudalBombeoNominal * (hora - inicio).TotalHours;
            }
        }

        return total;
    }

    private void UpdateNoise()
    {
        _noiseRincon5 = NextNoise();
        _noiseAriguanabo = NextNoise();
        _noiseBombeo = NextNoise();
        _noisePresion = NextNoise();
        _noiseCorrRincon5 = NextNoise();
        _noiseCorrAriguanabo = NextNoise();
        _noiseCorrBombeo = NextNoise();
        _noisePh = NextNoise();
        _noiseTurbidez = NextNoise();
        _noiseCloro = NextNoise();
        _noiseTemperatura = NextNoise();
        _noiseConductividad = NextNoise();
    }

    private double NextNoise() => _rng.NextDouble() * 2.0 - 1.0;

    private void UpdateOutputs()
    {
        CaudalRincon5 = Rincon5On ? Math.Round(CaudalRincon5Nominal + _noiseRincon5 * 4.0, 1) : 0.0;
        CorrienteRincon5 = Rincon5On ? Math.Round(146.0 + _noiseCorrRincon5 * 1.8, 1) : 0.0;

        CaudalAriguanabo = AriguanaboOn ? Math.Round(CaudalAriguanaboNominal + _noiseAriguanabo * 3.5, 1) : 0.0;
        CorrienteAriguanabo = AriguanaboOn ? Math.Round(92.0 + _noiseCorrAriguanabo * 1.5, 1) : 0.0;

        CaudalBombeo = BombeoOn ? Math.Round(CaudalBombeoNominal + _noiseBombeo * 6.0, 1) : 0.0;
        CorrienteBombeo = BombeoOn ? Math.Round(132.0 + _noiseCorrBombeo * 2.0, 1) : 0.0;

        if (BombeoOn)
        {
            var factor = Math.Clamp((Nivel - NivelMinSeguro) / 60.0, 0.0, 1.0);
            Presion = Math.Round(1.55 + 1.45 * factor + _noisePresion * 0.04, 2);

            var residencias = Math.Round(CaudalBombeo * RepartoResidencias, 1);
            var docencia = Math.Round(CaudalBombeo * RepartoDocencia, 1);
            var comedores = Math.Round(CaudalBombeo * RepartoComedores, 1);
            var hospital = Math.Round(Math.Max(0.0, CaudalBombeo - residencias - docencia - comedores), 1);
            CaudalResidencias = residencias;
            CaudalDocencia = docencia;
            CaudalComedores = comedores;
            CaudalHospital = hospital;
        }
        else
        {
            Presion = Math.Round(Math.Max(0.0, 0.30 + 0.10 * Nivel / 100.0 + _noisePresion * 0.02), 2);
            CaudalResidencias = 0.0;
            CaudalDocencia = 0.0;
            CaudalComedores = 0.0;
            CaudalHospital = 0.0;
        }
    }

    private void UpdateQuality()
    {
        var t = _tiempoTotalSeg;
        const double twoPi = Math.PI * 2.0;

        Ph = Math.Round(7.35 + 0.12 * Math.Sin(t / 18000.0) + _noisePh * 0.025, 2);
        Turbidez = Math.Round(Math.Max(0.05, 0.38 + 0.12 * Math.Sin(t / 25200.0 + 1.0) + _noiseTurbidez * 0.025), 2);
        Cloro = Math.Round(0.62 + 0.12 * Math.Sin(t / 32400.0 + 0.5) + _noiseCloro * 0.02, 2);
        Temperatura = Math.Round(27.2 + 1.2 * Math.Sin((t - 18000.0) / 86400.0 * twoPi) + _noiseTemperatura * 0.08, 1);
        Conductividad = Math.Round(560.0 + 30.0 * Math.Sin(t / 21600.0 + 2.0) + _noiseConductividad * 3.0, 0);
    }
}
