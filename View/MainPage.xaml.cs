using Microsoft.Maui.Dispatching;
using TermostatAndroid.View;
using TermostatAndroid.ViewModel;

namespace TermostatAndroid;

public partial class MainPage : ContentPage
{
    private readonly MainPageViewModel _viewModel;

    private readonly IDispatcherTimer _freshnessTimer;


    public MainPage()
    {
        InitializeComponent();

        _viewModel =
            new MainPageViewModel();

        BindingContext =
            _viewModel;

        _freshnessTimer = Dispatcher.CreateTimer();
        _freshnessTimer.Interval = TimeSpan.FromSeconds(1);
        _freshnessTimer.IsRepeating = true;
        _freshnessTimer.Tick += (_, _) =>
        {
            _viewModel.ExpireStaleCards();
            // The view model ignores this call if a polling session is active.
            // If a session ended unexpectedly, recover without navigation.
            _ = _viewModel.StartPolling();
        };
    }


    protected override void OnAppearing()
    {
        base.OnAppearing();

        _ = _viewModel.StartPolling();
        _freshnessTimer.Start();
    }


    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        _freshnessTimer.Stop();
        _viewModel.StopPolling();
    }


    private async void OnDetailsClicked(
     object sender,
     EventArgs e)
    {
        if (sender is not Button button)
            return;

        if (button.BindingContext
            is not EspCardViewModel card)
            return;

        card.ExpireIfStale();
        var espData = card.CurrentEspData;

        if (!card.IsOnline || espData == null)
            return;

        await Shell.Current.GoToAsync(
            nameof(DetailsPage),
            new Dictionary<string, object>
            {
                ["EspData"] = espData,
                ["IpAddress"] = card.IpAddress
            });
    }
    private async void OnSettingsClicked(
    object sender,
    EventArgs e)
    {
        await Shell.Current.GoToAsync(
            nameof(SettingsPage));
    }
}