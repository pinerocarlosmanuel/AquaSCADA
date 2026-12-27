using AquaScada.Core.Scada;
using AquaScada.Simulator;
using Xunit;

namespace AquaScada.Core.Tests;

public class PlantaSimuladaTests
{
    private static readonly TimeSpan FueraDeVentana = new(10, 0, 0);

    [Fact]
    public void EstadoInicialPorDefecto_EsCoherente()
    {
        var sim = new PlantaSimulada();

        Assert.Equal(new TimeSpan(16, 40, 0), sim.HoraSimulada);
        Assert.Equal(76.0, sim.Nivel, 1);
        Assert.Equal(2280, sim.Volumen, 0);
        Assert.Equal(85, sim.SetpointNivel);
        Assert.True(sim.AutoRincon5);
        Assert.True(sim.AutoBombeo);
        Assert.True(sim.Rincon5On);        // 76 % ≤ 85 % − 5 % → llenado automático en marcha
        Assert.False(sim.AriguanaboOn);
        Assert.False(sim.BombeoOn);        // 16:40 está fuera de la ventana de las 17:00
        Assert.Equal(0, sim.CaudalBombeo);
        Assert.Equal(920.0, sim.VolumenDia, 0); // solo la ventana de la mañana (2 h × 460 m³/h)
    }

    [Fact]
    public void LlenadoAutomatico_ArrancaSiNivelBajoObjetivo()
    {
        var sim = new PlantaSimulada(speedFactor: 1, nivelInicial: 70, horaInicial: FueraDeVentana);
        // 70 ≤ 85 − 5 → debe arrancar el llenado automático desde Rincón 5 en el constructor
        Assert.True(sim.Rincon5On);
        Assert.True(sim.CaudalRincon5 > 250);
        Assert.True(sim.CorrienteRincon5 > 120);
    }

    [Fact]
    public void Nivel_SubeConRincon5YSeDetieneEnObjetivo()
    {
        var sim = new PlantaSimulada(speedFactor: 60, nivelInicial: 78, horaInicial: FueraDeVentana);
        Assert.True(sim.Rincon5On); // 78 ≤ 80

        for (var i = 0; i < 60 && sim.Rincon5On; i++)
        {
            sim.Step(1); // 1 min simulado por paso
        }

        Assert.False(sim.Rincon5On);
        Assert.InRange(sim.Nivel, 85.0, 85.1);
        Assert.Equal(0, sim.CaudalRincon5);
        Assert.Equal(0, sim.CorrienteRincon5);
    }

    [Fact]
    public void BombeoProgramado_ArrancaEnVentanaYSeDetieneAlCerrar()
    {
        var sim = new PlantaSimulada(speedFactor: 60, nivelInicial: 76, horaInicial: new TimeSpan(16, 54, 0));
        Assert.False(sim.BombeoOn);

        sim.Step(5); // 16:59
        Assert.False(sim.BombeoOn);

        sim.Step(1); // llega a las 17:00:00
        sim.Step(0.5); // 17:00:30 → ventana 17:00–21:00 en curso
        Assert.True(sim.BombeoOn);
        Assert.True(sim.CaudalBombeo > 400);
        Assert.True(sim.Presion > 2.2);

        sim.Step(238.5); // 20:59, aún dentro de la ventana
        Assert.True(sim.BombeoOn);

        sim.Step(1); // llega a las 21:00:00
        sim.Step(0.5); // 21:00:30 → fin de la ventana
        Assert.False(sim.BombeoOn);
        Assert.Equal(0, sim.CaudalBombeo);
        Assert.Equal(0, sim.CaudalResidencias);
    }

    [Fact]
    public void BombeoManual_RechazaArranqueConNivelBajoYSeDetienePorMarchaEnSeco()
    {
        var bajo = new PlantaSimulada(speedFactor: 60, nivelInicial: 14, horaInicial: FueraDeVentana);
        bajo.ApplyCommand(PlantDevices.Rincon5, PlantSignals.Stop, null);
        var rechazo = bajo.ApplyCommand(PlantDevices.Bombeo, PlantSignals.Start, null);
        Assert.False(rechazo.Accepted);
        Assert.False(bajo.BombeoOn);

        var sim = new PlantaSimulada(speedFactor: 600, nivelInicial: 20, horaInicial: new TimeSpan(17, 0, 0));
        Assert.True(sim.Rincon5On);
        Assert.True(sim.BombeoOn); // ventana activa con nivel 20 % > 15 %
        sim.ApplyCommand(PlantDevices.Rincon5, PlantSignals.Stop, null);

        for (var i = 0; i < 10 && sim.BombeoOn; i++)
        {
            sim.Step(1); // 10 min simulados por paso, sin aporte de Rincón 5
        }

        Assert.False(sim.BombeoOn);
        Assert.True(sim.Nivel <= 8.001);
        Assert.Equal(0, sim.CaudalBombeo);

        // El programa automático no debe reintentar el arranque dentro de la misma ventana.
        sim.Step(5);
        Assert.True(sim.EnVentanaBombeo);
        Assert.False(sim.BombeoOn);
    }

    [Fact]
    public void Proteccion_NivelAlto_DetieneFuentesYRechazaArranque()
    {
        var sim = new PlantaSimulada(speedFactor: 600, nivelInicial: 94, horaInicial: FueraDeVentana);
        Assert.False(sim.Rincon5On); // 94 % ≥ objetivo 85 % → llenado automático en espera

        var start = sim.ApplyCommand(PlantDevices.Rincon5, PlantSignals.Start, null);
        Assert.True(start.Accepted);
        Assert.True(sim.Rincon5On);

        sim.Step(2); // 20 min simulados: 94 % + 100 m³ → supera el 97 %

        Assert.True(sim.Nivel >= 97.0);
        Assert.False(sim.Rincon5On);
        Assert.False(sim.ApplyCommand(PlantDevices.Rincon5, PlantSignals.Start, null).Accepted);
        Assert.False(sim.ApplyCommand(PlantDevices.Ariguanabo, PlantSignals.Start, null).Accepted);
    }

    [Fact]
    public void SetLevel_AjustaAlRangoYActivaLlenadoAutomatico()
    {
        var sim = new PlantaSimulada(speedFactor: 1, nivelInicial: 50, horaInicial: FueraDeVentana);
        sim.ApplyCommand(PlantDevices.Rincon5, PlantSignals.Stop, null);
        Assert.False(sim.AutoRincon5);

        var r = sim.ApplyCommand(PlantDevices.Tanque, PlantSignals.SetLevel, 150);
        Assert.True(r.Accepted);
        Assert.Equal(PlantaSimulada.SetpointMax, sim.SetpointNivel);
        Assert.True(sim.AutoRincon5);
        Assert.True(sim.Rincon5On); // 50 % ≤ 95 % − 5 %

        var r2 = sim.ApplyCommand(PlantDevices.Tanque, PlantSignals.SetLevel, null);
        Assert.False(r2.Accepted);

        var r3 = sim.ApplyCommand(PlantDevices.Tanque, PlantSignals.SetLevel, 20);
        Assert.True(r3.Accepted);
        Assert.Equal(PlantaSimulada.SetpointMin, sim.SetpointNivel);
        Assert.False(sim.Rincon5On); // 50 % ≥ objetivo 40 % → se detiene el llenado
    }

    [Fact]
    public void Ariguanabo_EsRespaldoManualYRechazaAuto()
    {
        var sim = new PlantaSimulada(speedFactor: 1, nivelInicial: 60, horaInicial: FueraDeVentana);
        sim.ApplyCommand(PlantDevices.Rincon5, PlantSignals.Stop, null);

        var start = sim.ApplyCommand(PlantDevices.Ariguanabo, PlantSignals.Start, null);
        Assert.True(start.Accepted);
        Assert.True(sim.AriguanaboOn);
        Assert.True(sim.CaudalAriguanabo > 150);
        Assert.True(sim.CorrienteAriguanabo > 80);

        Assert.False(sim.ApplyCommand(PlantDevices.Ariguanabo, PlantSignals.Auto, null).Accepted);

        var stop = sim.ApplyCommand(PlantDevices.Ariguanabo, PlantSignals.Stop, null);
        Assert.True(stop.Accepted);
        Assert.False(sim.AriguanaboOn);
        Assert.Equal(0, sim.CaudalAriguanabo);
    }

    [Fact]
    public void ComandosManuales_EnciendenApaganYReactivanAutomatismos()
    {
        var sim = new PlantaSimulada(speedFactor: 1, nivelInicial: 70, horaInicial: FueraDeVentana);
        Assert.True(sim.Rincon5On);

        var stop = sim.ApplyCommand(PlantDevices.Rincon5, PlantSignals.Stop, null);
        Assert.True(stop.Accepted);
        Assert.False(sim.Rincon5On);
        Assert.False(sim.AutoRincon5);

        var auto = sim.ApplyCommand(PlantDevices.Rincon5, PlantSignals.Auto, null);
        Assert.True(auto.Accepted);
        Assert.True(sim.AutoRincon5);
        Assert.True(sim.Rincon5On); // 70 % ≤ 80 %

        Assert.False(sim.BombeoOn); // 10:00 está fuera de ventana
        var startB = sim.ApplyCommand(PlantDevices.Bombeo, PlantSignals.Start, null);
        Assert.True(startB.Accepted);
        Assert.True(sim.BombeoOn);
        Assert.False(sim.AutoBombeo);
        Assert.True(sim.CaudalBombeo > 400);

        sim.Step(0.05); // el bombeo manual continúa fuera de la ventana
        Assert.True(sim.BombeoOn);

        var stopB = sim.ApplyCommand(PlantDevices.Bombeo, PlantSignals.Stop, null);
        Assert.True(stopB.Accepted);
        Assert.False(sim.BombeoOn);
        Assert.Equal(0, sim.CaudalBombeo);

        var autoB = sim.ApplyCommand(PlantDevices.Bombeo, PlantSignals.Auto, null);
        Assert.True(autoB.Accepted);
        Assert.True(sim.AutoBombeo);
        Assert.False(sim.BombeoOn); // fuera de ventana: el programa lo mantiene detenido
    }

    [Fact]
    public void ComandoDesconocido_SeRechaza()
    {
        var sim = new PlantaSimulada();
        Assert.False(sim.ApplyCommand(PlantDevices.Calidad, "reset", null).Accepted);
        Assert.False(sim.ApplyCommand(PlantDevices.Tanque, PlantSignals.Start, null).Accepted);
        Assert.False(sim.ApplyCommand(PlantDevices.Ariguanabo, PlantSignals.SetLevel, 50).Accepted);
    }

    [Fact]
    public void RepartoDeCaudalesYPresion_DependenDelNivel()
    {
        var normal = new PlantaSimulada(speedFactor: 1, nivelInicial: 45, horaInicial: new TimeSpan(17, 0, 0));
        Assert.True(normal.BombeoOn);
        Assert.InRange(normal.CaudalResidencias, 200, 214);
        Assert.InRange(normal.CaudalDocencia, 110, 119);
        Assert.InRange(normal.CaudalComedores, 88, 96);
        Assert.InRange(normal.CaudalHospital, 43, 49);
        var total = normal.CaudalResidencias + normal.CaudalDocencia + normal.CaudalComedores + normal.CaudalHospital;
        Assert.Equal(normal.CaudalBombeo, total, 1);
        Assert.InRange(normal.Presion, 2.35, 2.55);

        // Con nivel bajo la presión cae por debajo de 2 bar: riesgo para los pisos 3.º–5.º.
        var bajo = new PlantaSimulada(speedFactor: 1, nivelInicial: 20, horaInicial: new TimeSpan(17, 0, 0));
        Assert.True(bajo.BombeoOn);
        Assert.InRange(bajo.Presion, 1.75, 1.93);

        var parado = new PlantaSimulada(speedFactor: 1, nivelInicial: 50, horaInicial: FueraDeVentana);
        Assert.False(parado.BombeoOn);
        Assert.Equal(0, parado.CaudalResidencias);
        Assert.Equal(0, parado.CaudalHospital);
        Assert.InRange(parado.Presion, 0.30, 0.40);
    }

    [Fact]
    public void Snapshot_IncluyeTodasLasSenalesYCoincideConElCatalogo()
    {
        var sim = new PlantaSimulada();

        var completo = sim.Snapshot(includeQuality: true).ToList();
        var sinCalidad = sim.Snapshot(includeQuality: false).ToList();

        Assert.Equal(23, completo.Count);
        Assert.Equal(18, sinCalidad.Count);
        Assert.Contains(completo, p => p.Device == PlantDevices.Calidad && p.Variable == PlantSignals.Ph);
        Assert.DoesNotContain(sinCalidad, p => p.Device == PlantDevices.Calidad);
        Assert.All(completo, p => Assert.Equal(p.Device, PlantTopics.Telemetry(p.Device, p.Variable).Split('/')[2]));

        var catalogo = PlantCatalog.Default.Tags.Select(t => (t.Device, t.Variable)).ToHashSet();
        var telemetria = completo.Select(p => (p.Device, p.Variable)).ToHashSet();
        Assert.True(catalogo.SetEquals(telemetria));
    }

    [Theory]
    [InlineData(6, 29, false)]
    [InlineData(6, 30, true)]
    [InlineData(8, 29, true)]
    [InlineData(8, 30, false)]
    [InlineData(16, 59, false)]
    [InlineData(17, 0, true)]
    [InlineData(20, 59, true)]
    [InlineData(21, 0, false)]
    [InlineData(21, 59, false)]
    [InlineData(22, 0, true)]
    [InlineData(22, 59, true)]
    [InlineData(23, 0, false)]
    public void VentanasDeBombeo_SeDetectanCorrectamente(int hora, int minuto, bool esperado)
    {
        Assert.Equal(esperado, PlantaSimulada.EsVentanaBombeo(new TimeSpan(hora, minuto, 0)));
    }

    [Fact]
    public void CicloDiario_AcumulaLaNormaYSeReiniciaEnMedianoche()
    {
        // 06:29 → 06:30 arranca la ventana de la mañana.
        var sim = new PlantaSimulada(speedFactor: 600, nivelInicial: 85, horaInicial: new TimeSpan(6, 29, 0));
        sim.Step(0.1); // 1 min simulado → 06:30:00
        Assert.Equal(new TimeSpan(6, 30, 0), sim.HoraSimulada);
        sim.Step(0.05); // 06:30:30
        Assert.True(sim.BombeoOn);

        sim.Step(99.45); // 994,5 min simulados → 23:05 del mismo día
        Assert.Equal(new TimeSpan(23, 5, 0), sim.HoraSimulada);
        Assert.False(sim.BombeoOn);
        // 2 h + 4 h + 1 h = 7 h × 460 m³/h = 3 220 m³/día (norma histórica: 3 200 m³/día)
        Assert.InRange(sim.VolumenDia, 3219.0, 3221.0);

        sim.Step(6); // 60 min → 00:05 del día siguiente
        Assert.True(sim.HoraSimulada < TimeSpan.FromHours(1));
        Assert.Equal(0.0, sim.VolumenDia);
    }

    [Fact]
    public void Calidad_SeMantieneEnRangosNormales()
    {
        var sim = new PlantaSimulada(speedFactor: 1);
        var catalog = PlantCatalog.Default;

        for (var i = 0; i < 300; i++)
        {
            sim.Step(1);
            if (i % 10 != 0)
            {
                continue;
            }

            foreach (var tag in catalog.Tags.Where(t => t.InQuality))
            {
                var value = sim.Snapshot(true).First(p => p.Device == tag.Device && p.Variable == tag.Variable).Value;
                Assert.Equal(Core.Models.TagStatus.Normal, tag.Evaluate(value));
            }
        }
    }
}
