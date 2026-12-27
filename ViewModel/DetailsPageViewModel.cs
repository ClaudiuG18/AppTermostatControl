using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using TermostatAndroid.Model;
using TermostatAndroid.Service;

namespace TermostatAndroid.ViewModel;

public class DetailsPageViewModel : INotifyPropertyChanged
{
    private readonly EspService _espService = new();
    private readonly string _ipAddress;
    private readonly Command _saveCommand;
    private CancellationTokenSource? _pollingCts;
    private double _baselineSetpoint;
    private double _baselineCalibration;
    private double _setpoint;
    private double _calibTemp;
    private bool _saving;
    private bool _online;
    private int _saveGeneration;
    private EspData _data;
    private string _statusMessage = "";

    public DetailsPageViewModel(EspData espData, string ipAddress)
    {
        _data = espData;
        _ipAddress = ipAddress;
        Id = espData.Id;
        _baselineSetpoint = _setpoint = espData.Setpoint;
        _baselineCalibration = _calibTemp = espData.CalibTemp;
        _saveCommand = new Command(async () => await Save(), () => CanSave);
    }

    public string Id { get; }
    public double? Temp => _online ? _data.UsableTemperature : null;
    public double Hyst => _data.Hyst;
    public double ReportedSetpoint => _data.Setpoint;
    public double ReportedCalibration => _data.CalibTemp;

    public string ConnectionStatus => _online
        ? (_data.SensorValid == false ? "Online · senzor invalid" : "Online")
        : "Date indisponibile";
    public HeatingState HeatingState => HeatingStatus.FromRelay(_online ? _data.Relay : null);
    public string HeatingIcon => HeatingStatus.Icon(HeatingState);
    public string HeatingCaption => HeatingStatus.Caption(HeatingState);
    public string RelayText => !_online ? "Starea încălzirii necunoscută"
        : _data.Relay == 1 ? "Comandă încălzire PORNITĂ" : "Comandă încălzire OPRITĂ";

    public double Setpoint
    {
        get => _setpoint;
        set
        {
            if (_saving || EspContract.Same(_setpoint, value)) return;
            _setpoint = Math.Round(value, 1, MidpointRounding.AwayFromZero);
            OnPropertyChanged();
            NotifyControls();
        }
    }

    public double CalibTemp
    {
        get => _calibTemp;
        set
        {
            if (_saving || EspContract.Same(_calibTemp, value)) return;
            _calibTemp = Math.Round(value, 1, MidpointRounding.AwayFromZero);
            OnPropertyChanged();
            NotifyControls();
        }
    }

    private EspControl Draft => EspContract.Changes(_baselineSetpoint,
        _baselineCalibration, _setpoint, _calibTemp);

    public bool CanEdit => _online && !_saving;
    public bool CanSave => CanEdit && EspContract.IsValid(Draft);
    public ICommand SaveCommand => _saveCommand;

    public string StatusMessage
    {
        get => _statusMessage;
        private set { _statusMessage = value; OnPropertyChanged(); }
    }

    private void NotifyControls()
    {
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanSave));
        _saveCommand.ChangeCanExecute();
    }

    private void SetOnline(bool online)
    {
        _online = online;
        OnPropertyChanged(nameof(Temp));
        OnPropertyChanged(nameof(RelayText));
        OnPropertyChanged(nameof(HeatingState));
        OnPropertyChanged(nameof(HeatingIcon));
        OnPropertyChanged(nameof(HeatingCaption));
        OnPropertyChanged(nameof(ConnectionStatus));
        NotifyControls();
    }

    // Only update untouched drafts. The baseline of an edited field stays
    // unchanged until it has been checked against the ESP before saving.
    private void ApplyTelemetry(EspData data, bool resetDraft = false)
    {
        var changed = Draft;
        _data = data;

        if (resetDraft || !changed.Setpoint.HasValue)
        {
            _baselineSetpoint = _setpoint = data.Setpoint;
            OnPropertyChanged(nameof(Setpoint));
        }
        if (resetDraft || !changed.CalibTemp.HasValue)
        {
            _baselineCalibration = _calibTemp = data.CalibTemp;
            OnPropertyChanged(nameof(CalibTemp));
        }

        OnPropertyChanged(nameof(Hyst));
        OnPropertyChanged(nameof(ReportedSetpoint));
        OnPropertyChanged(nameof(ReportedCalibration));
        SetOnline(true);
    }

    private async Task Save()
    {
        if (!CanSave) return;

        var command = Draft;
        var baselineSetpoint = _baselineSetpoint;
        var baselineCalibration = _baselineCalibration;
        _saving = true;
        _saveGeneration++;
        NotifyControls();

        try
        {
            StatusMessage = "Verific setările actuale...";
            var fresh = await _espService.GetEspData(_ipAddress);
            if (fresh is null || fresh.Id != Id)
            {
                SetOnline(false);
                StatusMessage = "ESP indisponibil sau identificator diferit. Comanda nu a fost trimisă.";
                return;
            }

            if (EspContract.HasConflict(command, baselineSetpoint, baselineCalibration, fresh))
            {
                ApplyTelemetry(fresh, resetDraft: true);
                StatusMessage = "Setările au fost modificate între timp. Verifică noile valori.";
                return;
            }

            ApplyTelemetry(fresh);
            StatusMessage = "Se aplică setările...";
            var result = await _espService.SetControl(_ipAddress, Id, command);

            // A transport failure may be an applied command with a lost ACK.
            // Never resend automatically; refresh the actual values.
            var confirmed = await _espService.GetEspData(_ipAddress);
            if (confirmed is not null && confirmed.Id == Id)
                ApplyTelemetry(confirmed, resetDraft: true);
            else
                SetOnline(false);

            if (result.Outcome == ControlOutcome.Applied)
            {
                StatusMessage = result.Response?.SettingsPersisted switch
                {
                    true => "Setările au fost aplicate și salvate.",
                    false => "Setările au fost aplicate, dar salvarea persistentă a eșuat.",
                    null => "Setările au fost aplicate; salvarea persistentă nu este confirmată."
                };
                if (!_online)
                    StatusMessage += " Recitirea datelor a eșuat.";
            }
            else if (result.Outcome == ControlOutcome.Rejected)
                StatusMessage = result.Response?.Error is string error && !string.IsNullOrWhiteSpace(error)
                    ? $"ESP a respins comanda: {error}"
                    : "ESP a respins comanda.";
            else
                StatusMessage = "Rezultatul comenzii este neconfirmat. Verifică valorile raportate înainte de o nouă comandă.";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            SetOnline(false);
            StatusMessage = "Rezultatul comenzii este neconfirmat. Verifică starea ESP.";
        }
        finally
        {
            _saving = false;
            NotifyControls();
        }
    }

    public async Task StartPolling()
    {
        if (_pollingCts is { IsCancellationRequested: false }) return;
        using var session = new CancellationTokenSource();
        _pollingCts = session;
        var token = session.Token;
        SetOnline(false);
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (!_saving)
                {
                    int generation = _saveGeneration;
                    var data = await _espService.GetEspData(_ipAddress, token);
                    token.ThrowIfCancellationRequested();

                    if (!_saving && generation == _saveGeneration)
                    {
                        if (data is not null && data.Id == Id)
                            ApplyTelemetry(data);
                        else
                            SetOnline(false);
                    }
                }
                await Task.Delay(TimeSpan.FromSeconds(1), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_pollingCts, session))
                _pollingCts = null;
        }
    }

    public void StopPolling() => _pollingCts?.Cancel();

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
