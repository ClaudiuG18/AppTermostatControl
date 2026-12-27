using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Microsoft.Maui.ApplicationModel;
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
                // A slow or unreachable room must not delay all other rooms.
                var cards = EspCards.ToList();
                await Task.WhenAll(cards.Select(card => UpdateEsp(card, token)));

                await Task.Delay(TimeSpan.FromSeconds(1), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ESP polling stopped unexpectedly: {ex}");
            if (!token.IsCancellationRequested)
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    if (ReferenceEquals(_pollingCts, session))
                        foreach (var card in EspCards) card.RequestFailed();
                });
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

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            token.ThrowIfCancellationRequested();
            if (!EspCards.Contains(card)) return;

            if (data != null)
                card.UpdateData(data);
            else
                card.RequestFailed();
        });
    }

    public void ExpireStaleCards()
    {
        foreach (var card in EspCards)
            card.ExpireIfStale();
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