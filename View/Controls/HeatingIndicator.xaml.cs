using TermostatAndroid.Model;

namespace TermostatAndroid.View.Controls;

public partial class HeatingIndicator : ContentView
{
    public static readonly BindableProperty StateProperty = BindableProperty.Create(
        nameof(State),
        typeof(HeatingState),
        typeof(HeatingIndicator),
        HeatingState.Unknown,
        propertyChanged: (bindable, _, _) => ((HeatingIndicator)bindable).UpdateAppearance());

    public HeatingState State
    {
        get => (HeatingState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public HeatingIndicator()
    {
        InitializeComponent();
        UpdateAppearance();
    }

    private void UpdateAppearance()
    {
        ActiveIcon.IsVisible = State == HeatingState.On;
        OffIcon.IsVisible = State == HeatingState.Off;
        UnknownIcon.IsVisible = !ActiveIcon.IsVisible && !OffIcon.IsVisible;

        var (background, stroke, foreground, text, accessibleText) = State switch
        {
            HeatingState.On => ("#FFEDD5", "#FDBA74", "#9A3412", "Încălzire · ON",
                "Comandă încălzire raportată de ESP: pornită"),
            HeatingState.Off => ("#E2E8F0", "#94A3B8", "#334155", "Încălzire · OFF",
                "Comandă încălzire raportată de ESP: oprită"),
            _ => ("#F1F5F9", "#CBD5E1", "#475569", "Încălzire · Necunoscută",
                "Starea comenzii de încălzire este necunoscută; date indisponibile")
        };

        Pill.BackgroundColor = Color.FromArgb(background);
        Pill.Stroke = new SolidColorBrush(Color.FromArgb(stroke));
        StateLabel.TextColor = Color.FromArgb(foreground);
        StateLabel.Text = text;
        SemanticProperties.SetDescription(StateLabel, accessibleText);
    }
}
