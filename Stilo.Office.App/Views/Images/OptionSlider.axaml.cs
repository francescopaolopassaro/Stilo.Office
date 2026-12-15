using Avalonia;
using Avalonia.Controls;

namespace Stilo.Office.App.Views.Images;

/// <summary>Etichetta + slider + valore, per la barra delle opzioni degli strumenti.</summary>
public sealed partial class OptionSlider : UserControl
{
    public static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<OptionSlider, string?>(nameof(Label));
    public static readonly StyledProperty<double> MinimumProperty = AvaloniaProperty.Register<OptionSlider, double>(nameof(Minimum), 0);
    public static readonly StyledProperty<double> MaximumProperty = AvaloniaProperty.Register<OptionSlider, double>(nameof(Maximum), 100);
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<OptionSlider, double>(nameof(Value), 0, defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
    public static readonly StyledProperty<string> SuffixProperty = AvaloniaProperty.Register<OptionSlider, string>(nameof(Suffix), "");

    public OptionSlider() => InitializeComponent();

    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public double Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Suffix { get => GetValue(SuffixProperty); set => SetValue(SuffixProperty, value); }

    /// <summary>Il valore è cambiato (per l'utente o da codice).</summary>
    public event Action<double>? ValueChanged;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (LabelText is null) return;
        if (change.Property == LabelProperty) LabelText.Text = Label;
        else if (change.Property == MinimumProperty) Track.Minimum = Minimum;
        else if (change.Property == MaximumProperty) Track.Maximum = Maximum;
        else if (change.Property == SuffixProperty) ValueText.Text = Math.Round(Value) + Suffix;
        else if (change.Property == ValueProperty)
        {
            if (Math.Abs(Track.Value - Value) > 1e-9) Track.Value = Value;
            ValueText.Text = Math.Round(Value) + Suffix;
            ValueChanged?.Invoke(Value);
        }
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);
        LabelText.Text = Label;
        Track.Minimum = Minimum; Track.Maximum = Maximum; Track.Value = Value;
        ValueText.Text = Math.Round(Value) + Suffix;
        Track.PropertyChanged += (_, a) =>
        {
            if (a.Property == Avalonia.Controls.Primitives.RangeBase.ValueProperty && Math.Abs(Value - Track.Value) > 1e-9) Value = Track.Value;
        };
    }
}
