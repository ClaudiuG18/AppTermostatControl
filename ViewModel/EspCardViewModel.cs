using System.ComponentModel;
using TermostatAndroid.Model;

namespace TermostatAndroid.ViewModel;

public class EspCardViewModel : INotifyPropertyChanged
{
    public const long TelemetryMaxAgeMs = 8_000;
    private readonly EspConfig _config;
    private readonly Func<long> _clock;
    private EspData? _data;
    private long _lastValidTelemetry;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id => _config.Id;
    public string Name => _config.Name;
    public string IpAddress => _config.IpAddress;

    public bool IsOnline => _data is not null;
    public string ConnectionStatus => !IsOnline ? "Offline"
        : _data?.SensorValid == false ? "Online · senzor invalid" : "Online";

    public double? Temp => _data?.UsableTemperature;
    public double? Hum => _data?.UsableHumidity;
    public double? Setpoint => _data?.Setpoint;
    public double? CalibTemp => _data?.CalibTemp;
    public int? Relay => _data?.Relay;
    public HeatingState HeatingState => HeatingStatus.FromRelay(Relay);
    public string HeatingIcon => HeatingStatus.Icon(HeatingState);
    public string HeatingCaption => HeatingStatus.Caption(HeatingState);
    public string RelayText => Relay switch
    {
        1 => "Comandă încălzire PORNITĂ",
        0 => "Comandă încălzire OPRITĂ",
        _ => "Starea încălzirii necunoscută"
    };

    public EspData? CurrentEspData => _data;

    public EspCardViewModel(EspConfig config, Func<long>? clock = null)
    {
        _config = config;
        _clock = clock ?? (() => Environment.TickCount64);
    }

    public void UpdateData(EspData data)
    {
        _lastValidTelemetry = _clock();
        _data = data;
        NotifyState();
    }

    public void RequestFailed()
    {
        // Keep the configured device visible, but do not expose stale readings
        // or allow navigation to controls after a failed telemetry request.
        if (_data is null) return;
        _data = null;
        NotifyState();
    }

    public void ExpireIfStale()
    {
        if (_data is not null && _clock() - _lastValidTelemetry >= TelemetryMaxAgeMs)
            RequestFailed();
    }

    private void NotifyState()
    {
        foreach (var property in new[] {
            nameof(IsOnline), nameof(ConnectionStatus), nameof(Temp), nameof(Hum),
            nameof(Setpoint), nameof(CalibTemp), nameof(Relay), nameof(RelayText), nameof(HeatingState), nameof(HeatingIcon), nameof(HeatingCaption),
            nameof(CurrentEspData) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }
}
