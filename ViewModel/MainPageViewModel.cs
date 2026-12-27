using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using TermostatAndroid.Service;

namespace TermostatAndroid.ViewModel;

public class MainPageViewModel : INotifyPropertyChanged
{
    private readonly EspService _espService;
    private readonly EspConfigService _configService;

    private CancellationTokenSource? _pollingCts;

    public ObservableCollection<EspCardViewModel> EspCards { get; }
        = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public ICommand RefreshCommand { get; }

    public MainPageViewModel()
    {
        _espService = new EspService();
        _configService = new EspConfigService();

        RefreshCommand = new Command(async () =>
        {
            // Refresh must restart polling, not just recreate offline cards.
            StopPolling();
            await StartPolling();
        });

    }

    // =====================================================
    // ÎNCARCĂ ESP-URILE
    // =====================================================

    private void LoadEspConfigs()
    {
        EspCards.Clear();

        var configs = _configService.GetAll();

        foreach (var config in configs)
        {
            EspCards.Add(
                new EspCardViewModel(config)
            );
        }
    }

    // =====================================================
    // POLLING
    // =====================================================

    public async Task StartPolling()
    {
        if (_pollingCts is { IsCancellationRequested: false })
            return;

        using var session = new CancellationTokenSource();
        _pollingCts = session;
        var token = session.Token;

        try
        {
            LoadEspConfigs();
            while (!token.IsCancellationRequested)
            {
                foreach (var card in EspCards.ToList())
                {
                    token.ThrowIfCancellationRequested();
                    await UpdateEsp(card, token);
                }

                await Task.Delay(TimeSpan.FromSeconds(1), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_pollingCts, session))
                _pollingCts = null;
        }
    }

    private async Task UpdateEsp(
        EspCardViewModel card, CancellationToken token)
    {
        var data =
            await _espService.GetEspData(
                card.IpAddress, token
            );

        token.ThrowIfCancellationRequested();
        if (data != null)
        {
            card.UpdateData(data);
        }
        else
        {
            card.RequestFailed();
        }
    }

    // =====================================================
    // STOP POLLING
    // =====================================================

    public void StopPolling()
    {
        _pollingCts?.Cancel();
    }

    // =====================================================
    // PROPERTY CHANGED
    // =====================================================

    private void OnPropertyChanged(
        [CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName)
        );
    }
}