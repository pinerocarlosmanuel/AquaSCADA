using System.Collections.ObjectModel;
using AquaScada.App.Controls;
using AquaScada.Core.Models;
using AquaScada.Core.Scada;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AquaScada.App.ViewModels;

/// <summary>
/// ViewModel principal: gestiona la conexión MQTT, el estado de las señales de la red de
/// bombeo UCI (Rincón 5, Ariguanabo, tanque apoyado, bombeo al campus y calidad), la gráfica
/// de tendencias, el control de bombas/nivel objetivo y el registro de eventos.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan ChartWindow = TimeSpan.FromSeconds(180);
    private static readonly TimeSpan SparkWindow = TimeSpan.FromSeconds(60);
    private const int MaxLogEntries = 250;
    private const double PresionMinimaRed = 2.0;

    private readonly ScadaEngine _engine;
    private readonly DispatcherTimer _tickTimer;
    private readonly Dictionary<string, TagViewModel> _tagsByTopic = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TagViewModel> _tagsById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> _malformedThrottle = new(StringComparer.Ordinal);
    private bool _hasTelemetry;
    private bool _presionBaja;
    private bool _disposed;

    // ───────────── Colecciones enlazadas ─────────────
    public ObservableCollection<TagViewModel> KpiTags { get; } = new();
    public ObservableCollection<TagViewModel> QualityTags { get; } = new();
    public ObservableCollection<TagViewModel> ChartTagOptions { get; } = new();
    public ObservableCollection<LogEntryVm> LogEntries { get; } = new();

    // ───────────── Conexión ─────────────
    [ObservableProperty] private string _brokerHost = "localhost";
    [ObservableProperty] private string _brokerPortText = "1883";
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isConnecting;
    [ObservableProperty] private string _connectionStatusText = "Desconectado";
    [ObservableProperty] private string _connectButtonText = "Conectar";
    [ObservableProperty] private bool _canEditBroker = true;

    public bool IsConnOk => IsConnected;
    public bool IsConnBusy => !IsConnected && IsConnecting;
    public bool IsConnOff => !IsConnected && !IsConnecting;

    // ───────────── Tendencia ─────────────
    [ObservableProperty] private TagViewModel? _selectedChartTag;
    [ObservableProperty] private IReadOnlyList<TrendPoint> _chartPoints = Array.Empty<TrendPoint>();

    // ───────────── Control ─────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SetpointLabel))]
    private double _setpoint = 85;

    public string SetpointLabel => $"{Setpoint:F0} %";

    // ───────────── Pie de página ─────────────
    [ObservableProperty] private string _messagesText = "0";
    [ObservableProperty] private string _lastUpdateText = "--:--:--";
    [ObservableProperty] private string _footerInfo = "";

    public string LogCountText => $"{LogEntries.Count} eventos";

    // ───────────── Señales derivadas para el sinóptico y el control ─────────────
    public bool HasTelemetry => _hasTelemetry;

    /// <summary>true solo si la señal principal del tanque está llegando (no obsoleta).</summary>
    public bool IsPlantDataFresh => _tagsById["tanque.nivel"] is { HasValue: true, IsStale: false };

    public double Nivel => ValueOf("tanque.nivel");
    public double Volumen => ValueOf("tanque.volumen");

    public bool Rincon5On => ValueOf("rincon5.estado") >= 0.5;
    public bool AriguanaboOn => ValueOf("ariguanabo.estado") >= 0.5;
    public bool BombeoOn => ValueOf("bombeo.estado") >= 0.5;

    public double CaudalRincon5 => ValueOf("rincon5.caudal");
    public double CaudalAriguanabo => ValueOf("ariguanabo.caudal");
    public double CaudalBombeo => ValueOf("bombeo.caudal");
    public double Presion => ValueOf("bombeo.presion");

    public double CaudalResidencias => ValueOf("residencias.caudal");
    public double CaudalDocencia => ValueOf("docencia.caudal");
    public double CaudalComedores => ValueOf("comedores.caudal");
    public double CaudalHospital => ValueOf("hospital.caudal");

    public TagViewModel Rincon5State => _tagsById["rincon5.estado"];
    public TagViewModel AriguanaboState => _tagsById["ariguanabo.estado"];
    public TagViewModel BombeoState => _tagsById["bombeo.estado"];

    public string SetpointActualText => _tagsById.TryGetValue("tanque.setpoint", out var vm) && vm.HasValue
        ? $"{vm.DisplayValue} {vm.Unit}".TrimEnd()
        : "-- %";

    public string SetpointActualLabel => $"Actual: {SetpointActualText}";

    public MainWindowViewModel()
    {
        _engine = new ScadaEngine();
        _engine.TagUpdated += OnTagUpdated;
        _engine.MalformedMessage += OnMalformedMessage;
        _engine.CommandPublished += OnCommandPublished;
        _engine.ConnectionChanged += OnConnectionChanged;
        _engine.EngineError += OnEngineError;

        foreach (var def in _engine.Catalog.Tags)
        {
            var vm = new TagViewModel(def);
            _tagsByTopic[def.Topic] = vm;
            _tagsById[def.Id] = vm;
            if (def.InKpi)
            {
                KpiTags.Add(vm);
            }

            if (def.InQuality)
            {
                QualityTags.Add(vm);
            }

            if (def.InChart && def.Kind == TagKind.Analog)
            {
                ChartTagOptions.Add(vm);
            }
        }

        _selectedChartTag = _tagsById["tanque.nivel"];
        FooterInfo = $"Cliente MQTT: -- · Tópico raíz: {PlantTopics.AllTelemetry} · Ventana de tendencia: 3 min";

        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tickTimer.Tick += (_, _) => OnTick();
    }

    /// <summary>Arranque: registra el inicio y se conecta automáticamente al broker configurado.</summary>
    public async Task InitializeAsync()
    {
        AddLog(LogLevel.Info, "AquaSCADA iniciado · SCADA de bombeo de agua UCI (Rincón 5 → tanque apoyado → campus).");
        AddLog(LogLevel.Info, $"Conectando al broker MQTT {BrokerHost}:{BrokerPortText}…");
        _tickTimer.Start();
        await ConnectAsync();
    }

    // ───────────────────────── Conexión ─────────────────────────

    private bool CanToggleConnect() => !IsConnecting;

    [RelayCommand(CanExecute = nameof(CanToggleConnect))]
    private async Task ToggleConnectAsync()
    {
        if (IsConnected)
        {
            await DisconnectAsync();
        }
        else
        {
            await ConnectAsync();
        }
    }

    private async Task ConnectAsync()
    {
        if (IsConnected || IsConnecting)
        {
            return;
        }

        var host = BrokerHost.Trim();
        if (host.Length == 0)
        {
            AddLog(LogLevel.Error, "Indica la dirección del broker MQTT (p. ej. localhost).");
            return;
        }

        if (!int.TryParse(BrokerPortText.Trim(), out var port) || port is < 1 or > 65535)
        {
            AddLog(LogLevel.Error, "Puerto MQTT inválido: debe ser un número entre 1 y 65535.");
            return;
        }

        IsConnecting = true;
        try
        {
            await _engine.ConnectAsync(host, port);
        }
        catch (Exception ex)
        {
            IsConnecting = false;
            AddLog(LogLevel.Error, $"No se pudo conectar a {host}:{port} — {ex.GetBaseException().Message}");
            AddLog(LogLevel.Info, "Verifica que el broker esté en ejecución (p. ej. «mosquitto -v») y pulsa Conectar.");
        }
    }

    private async Task DisconnectAsync()
    {
        await _engine.DisconnectAsync();
    }

    partial void OnIsConnectedChanged(bool value)
    {
        OnPropertyChanged(nameof(IsConnOk));
        OnPropertyChanged(nameof(IsConnBusy));
        OnPropertyChanged(nameof(IsConnOff));
        UpdateConnectionUi();
        NotifyDeviceCommands();
    }

    partial void OnIsConnectingChanged(bool value)
    {
        ToggleConnectCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsConnOk));
        OnPropertyChanged(nameof(IsConnBusy));
        OnPropertyChanged(nameof(IsConnOff));
        UpdateConnectionUi();
    }

    private void UpdateConnectionUi()
    {
        ConnectionStatusText = IsConnected ? "Conectado" : IsConnecting ? "Conectando…" : "Desconectado";
        ConnectButtonText = IsConnected ? "Desconectar" : IsConnecting ? "Conectando…" : "Conectar";
        CanEditBroker = !IsConnected && !IsConnecting;
    }

    // ───────────────────────── Eventos del motor (hilo de fondo → UI) ─────────────────────────

    private static void Post(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.UIThread.Post(action);
        }
    }

    private void OnTagUpdated(TagUpdate update) => Post(() => HandleUpdate(update));

    private void OnMalformedMessage(string topic, string error) => Post(() =>
    {
        var now = DateTime.UtcNow;
        if (_malformedThrottle.TryGetValue(topic, out var last) && now - last < TimeSpan.FromSeconds(5))
        {
            return;
        }

        _malformedThrottle[topic] = now;
        AddLog(LogLevel.Warning, $"Mensaje MQTT inválido en {topic}: {error}");
    });

    private void OnCommandPublished(string device, string payload) =>
        Post(() => AddLog(LogLevel.Command, $"→ {DescribeCommand(device, payload)}"));

    private void OnEngineError(string message) => Post(() => AddLog(LogLevel.Error, message));

    private void OnConnectionChanged(bool connected, string? detail) => Post(() =>
    {
        IsConnecting = false;
        IsConnected = connected;
        if (connected)
        {
            AddLog(LogLevel.Success, $"Conectado al broker MQTT {detail} (cliente {_engine.ClientId}).");
            AddLog(LogLevel.Info, $"Suscrito a {PlantTopics.AllTelemetry} · esperando telemetría de la red UCI…");
            FooterInfo = $"Cliente MQTT: {_engine.ClientId} · Tópico raíz: {PlantTopics.AllTelemetry} · Ventana de tendencia: 3 min";
            OnPropertyChanged(nameof(FooterInfo));
        }
        else if (detail is null)
        {
            AddLog(LogLevel.Info, "Desconectado del broker MQTT.");
        }
        else
        {
            AddLog(LogLevel.Error, $"Conexión perdida con el broker MQTT: {detail}");
        }
    });

    // ───────────────────────── Telemetría ─────────────────────────

    private void HandleUpdate(TagUpdate update)
    {
        var sample = update.Sample;
        if (!_tagsByTopic.TryGetValue(sample.Topic, out var vm))
        {
            // Señal MQTT no catalogada: se registra dinámicamente para verla en tendencias.
            var def = PlantCatalog.CreateDynamic(sample.Device, sample.Variable, sample.Unit);
            vm = new TagViewModel(def);
            _tagsByTopic[sample.Topic] = vm;
            _tagsById[def.Id] = vm;
            ChartTagOptions.Add(vm);
            if (update.IsNewSignal)
            {
                AddLog(LogLevel.Info, $"Nueva señal MQTT detectada: {sample.Topic} = {vm.DisplayValue} {def.Unit}".TrimEnd());
            }
        }

        var def2 = vm.Definition;
        var hadValue = vm.HasValue;
        var prevValue = vm.Value;
        var prevBool = prevValue >= 0.5;
        var prevStatus = vm.Status;

        vm.Apply(sample);

        if (!hadValue && !_hasTelemetry)
        {
            _hasTelemetry = true;
            AddLog(LogLevel.Info, "Telemetría recibida: la red de bombeo UCI está en línea.");
        }

        // Sparkline de tarjetas KPI
        if (def2.InKpi)
        {
            var hist = _engine.GetHistory(sample.Topic);
            if (hist is not null)
            {
                vm.SparkPoints = ToTrend(hist.SnapshotSince(DateTimeOffset.Now - SparkWindow));
            }
        }

        if (ReferenceEquals(vm, SelectedChartTag))
        {
            UpdateChart();
        }

        // Detección de cambios para el registro de eventos
        if (def2.Id == "bombeo.estado" && sample.Value < 0.5)
        {
            _presionBaja = false;
        }

        if (hadValue)
        {
            var isOn = sample.Value >= 0.5;
            if (def2.Kind == TagKind.Boolean && prevBool != isOn)
            {
                AddLog(LogLevel.Info, $"{def2.DisplayName}: {(isOn ? def2.OnText ?? "ON" : def2.OffText ?? "OFF")}");
            }
            else if (def2.Id == "tanque.setpoint" && Math.Abs(prevValue - sample.Value) > 0.01)
            {
                AddLog(LogLevel.Info, $"Nivel objetivo de llenado actualizado: {vm.DisplayValue} {def2.Unit}".TrimEnd());
            }
            else if (def2.HasNormalRange && def2.Kind == TagKind.Analog && prevStatus != vm.Status)
            {
                if (vm.Status == TagStatus.Warning)
                {
                    AddLog(LogLevel.Warning, $"ALERTA · {def2.DisplayName} fuera de rango: {vm.DisplayValue} {def2.Unit} ({vm.RangeText})".TrimEnd());
                }
                else
                {
                    AddLog(LogLevel.Success, $"{def2.DisplayName} volvió al rango normal: {vm.DisplayValue} {def2.Unit}".TrimEnd());
                }
            }
        }

        // Aviso específico de presión baja con el bombeo al campus en marcha (afectación a pisos superiores)
        if (def2.Id == "bombeo.presion")
        {
            if (!BombeoOn)
            {
                _presionBaja = false;
            }
            else if (sample.Value < PresionMinimaRed && !_presionBaja)
            {
                _presionBaja = true;
                AddLog(LogLevel.Warning, $"Presión baja en la red del campus ({vm.DisplayValue} bar): riesgo de afectación en pisos superiores (3.º–5.º).");
            }
            else if (sample.Value >= PresionMinimaRed && _presionBaja)
            {
                _presionBaja = false;
                AddLog(LogLevel.Success, $"Presión de red recuperada: {vm.DisplayValue} bar.");
            }
        }

        LastUpdateText = DateTime.Now.ToString("HH:mm:ss");
        NotifySynoptic();
    }

    private void NotifySynoptic()
    {
        OnPropertyChanged(nameof(HasTelemetry));
        OnPropertyChanged(nameof(IsPlantDataFresh));
        OnPropertyChanged(nameof(Nivel));
        OnPropertyChanged(nameof(Volumen));
        OnPropertyChanged(nameof(Rincon5On));
        OnPropertyChanged(nameof(AriguanaboOn));
        OnPropertyChanged(nameof(BombeoOn));
        OnPropertyChanged(nameof(CaudalRincon5));
        OnPropertyChanged(nameof(CaudalAriguanabo));
        OnPropertyChanged(nameof(CaudalBombeo));
        OnPropertyChanged(nameof(Presion));
        OnPropertyChanged(nameof(CaudalResidencias));
        OnPropertyChanged(nameof(CaudalDocencia));
        OnPropertyChanged(nameof(CaudalComedores));
        OnPropertyChanged(nameof(CaudalHospital));
        OnPropertyChanged(nameof(SetpointActualText));
        OnPropertyChanged(nameof(SetpointActualLabel));
    }

    private double ValueOf(string id) =>
        _tagsById.TryGetValue(id, out var vm) && vm.HasValue ? vm.Value : 0.0;

    private void OnTick()
    {
        var now = DateTimeOffset.Now;
        foreach (var vm in _tagsByTopic.Values)
        {
            vm.MarkStaleIfNeeded(now, StaleAfter);
        }

        if (SelectedChartTag is not null)
        {
            UpdateChart();
        }

        OnPropertyChanged(nameof(IsPlantDataFresh));
        MessagesText = _engine.MessagesReceived.ToString("N0");
    }

    // ───────────────────────── Tendencia ─────────────────────────

    partial void OnSelectedChartTagChanged(TagViewModel? value) => UpdateChart();

    private void UpdateChart()
    {
        var vm = SelectedChartTag;
        if (vm is null)
        {
            ChartPoints = Array.Empty<TrendPoint>();
            return;
        }

        var hist = _engine.GetHistory(vm.Definition.Topic);
        ChartPoints = hist is null
            ? Array.Empty<TrendPoint>()
            : ToTrend(hist.SnapshotSince(DateTimeOffset.Now - ChartWindow));
    }

    private static IReadOnlyList<TrendPoint> ToTrend(TagSample[] samples)
    {
        if (samples.Length == 0)
        {
            return Array.Empty<TrendPoint>();
        }

        var list = new List<TrendPoint>(samples.Length);
        foreach (var s in samples)
        {
            list.Add(new TrendPoint(s.Timestamp, s.Value));
        }

        return list;
    }

    // ───────────────────────── Comandos hacia la red ─────────────────────────

    private bool CanSendCommand() => IsConnected;

    private void NotifyDeviceCommands()
    {
        StartRincon5Command.NotifyCanExecuteChanged();
        StopRincon5Command.NotifyCanExecuteChanged();
        AutoRincon5Command.NotifyCanExecuteChanged();
        StartAriguanaboCommand.NotifyCanExecuteChanged();
        StopAriguanaboCommand.NotifyCanExecuteChanged();
        StartBombeoCommand.NotifyCanExecuteChanged();
        StopBombeoCommand.NotifyCanExecuteChanged();
        AutoBombeoCommand.NotifyCanExecuteChanged();
        ApplySetpointCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanSendCommand))]
    private Task StartRincon5Async() => SendCommandAsync(PlantDevices.Rincon5, PlantSignals.Start, null);

    [RelayCommand(CanExecute = nameof(CanSendCommand))]
    private Task StopRincon5Async() => SendCommandAsync(PlantDevices.Rincon5, PlantSignals.Stop, null);

    [RelayCommand(CanExecute = nameof(CanSendCommand))]
    private Task AutoRincon5Async() => SendCommandAsync(PlantDevices.Rincon5, PlantSignals.Auto, null);

    [RelayCommand(CanExecute = nameof(CanSendCommand))]
    private Task StartAriguanaboAsync() => SendCommandAsync(PlantDevices.Ariguanabo, PlantSignals.Start, null);

    [RelayCommand(CanExecute = nameof(CanSendCommand))]
    private Task StopAriguanaboAsync() => SendCommandAsync(PlantDevices.Ariguanabo, PlantSignals.Stop, null);

    [RelayCommand(CanExecute = nameof(CanSendCommand))]
    private Task StartBombeoAsync() => SendCommandAsync(PlantDevices.Bombeo, PlantSignals.Start, null);

    [RelayCommand(CanExecute = nameof(CanSendCommand))]
    private Task StopBombeoAsync() => SendCommandAsync(PlantDevices.Bombeo, PlantSignals.Stop, null);

    [RelayCommand(CanExecute = nameof(CanSendCommand))]
    private Task AutoBombeoAsync() => SendCommandAsync(PlantDevices.Bombeo, PlantSignals.Auto, null);

    [RelayCommand(CanExecute = nameof(CanSendCommand))]
    private async Task ApplySetpointAsync()
    {
        var value = Math.Clamp(Math.Round(Setpoint), 40, 95);
        Setpoint = value;
        await SendCommandAsync(PlantDevices.Tanque, PlantSignals.SetLevel, value);
    }

    private async Task SendCommandAsync(string device, string command, double? value)
    {
        if (!_engine.IsConnected)
        {
            AddLog(LogLevel.Warning, "Sin conexión con el broker: el comando no se envió.");
            return;
        }

        var ok = await _engine.SendCommandAsync(device, command, value);
        if (!ok)
        {
            AddLog(LogLevel.Error, $"No se pudo publicar el comando {command} hacia {device}.");
        }
    }

    private static string DescribeCommand(string device, string payload)
    {
        var deviceName = device switch
        {
            PlantDevices.Rincon5 => "Pozo Rincón 5",
            PlantDevices.Ariguanabo => "Fuente alternativa Ariguanabo",
            PlantDevices.Tanque => "Tanque apoyado",
            PlantDevices.Bombeo => "Estación de bombeo al campus",
            _ => device,
        };

        if (!CommandCodec.TryDecode(payload, out var cmd) || cmd is null)
        {
            return $"{deviceName}: {payload}";
        }

        var action = cmd.Command switch
        {
            PlantSignals.Start => "MARCHA",
            PlantSignals.Stop => "PARO",
            PlantSignals.Auto => "AUTOMÁTICO",
            PlantSignals.SetLevel => $"NIVEL OBJETIVO {cmd.Value?.ToString("F0") ?? "?"} % (llenado automático)",
            _ => cmd.Command.ToUpperInvariant(),
        };

        return $"{deviceName}: {action}  ·  publicado en {PlantTopics.Command(device)}";
    }

    // ───────────────────────── Registro de eventos ─────────────────────────

    private void AddLog(LogLevel level, string message)
    {
        LogEntries.Add(new LogEntryVm(DateTime.Now, level, message));
        while (LogEntries.Count > MaxLogEntries)
        {
            LogEntries.RemoveAt(0);
        }

        OnPropertyChanged(nameof(LogCountText));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tickTimer.Stop();
        _engine.TagUpdated -= OnTagUpdated;
        _engine.MalformedMessage -= OnMalformedMessage;
        _engine.CommandPublished -= OnCommandPublished;
        _engine.ConnectionChanged -= OnConnectionChanged;
        _engine.EngineError -= OnEngineError;

        try
        {
            _engine.DisposeAsync().AsTask().Wait(TimeSpan.FromMilliseconds(1500));
        }
        catch
        {
            // cierre de la app: ignorar errores de desconexión
        }
    }
}
