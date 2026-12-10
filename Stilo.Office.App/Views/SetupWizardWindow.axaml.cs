using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.App.Systems;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views;

/// <summary>
/// Configurazione guidata di Stilo Office (primo avvio o dalle Impostazioni): lingua (applicata subito a shell e
/// componenti tramite <see cref="Loc"/>), associazioni file, riepilogo.
/// </summary>
public partial class SetupWizardWindow : Window
{
    private const int LastStep = 2;
    private int _step;

    public SetupWizardWindow()
    {
        InitializeComponent();
        BuildLanguages();
        Loc.Instance.Changed += OnLanguageChanged;
        Closed += (_, _) =>
        {
            Loc.Instance.Changed -= OnLanguageChanged;
            OfficeSetup.MarkDone();
        };
        Refresh();
    }

    private void OnLanguageChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);

    private void BuildLanguages()
    {
        LangPanel.Children.Clear();
        foreach (var lang in Loc.Instance.Languages)
        {
            var code = lang.Code;
            var radio = new RadioButton
            {
                Classes = { "lang" },
                GroupName = "lang",
                IsChecked = code == Loc.Instance.Code,
                Content = new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    Spacing = 12,
                    Children =
                    {
                        new Border
                        {
                            Width = 34, Height = 34, CornerRadius = new Avalonia.CornerRadius(10),
                            Background = Avalonia.Media.Brush.Parse("#F3E7C6"),
                            Child = new TextBlock
                            {
                                Text = code.ToUpperInvariant(), FontSize = 11.5, FontWeight = Avalonia.Media.FontWeight.Bold,
                                Foreground = Avalonia.Media.Brush.Parse("#7F5E27"),
                                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                            },
                        },
                        new TextBlock { Text = lang.Name, FontSize = 15, FontWeight = Avalonia.Media.FontWeight.SemiBold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center },
                    },
                },
            };
            radio.IsCheckedChanged += (_, _) =>
            {
                if (radio.IsChecked == true) Loc.Instance.SetLanguage(code);
            };
            LangPanel.Children.Add(radio);
        }
    }

    private void Refresh()
    {
        Step1.IsVisible = _step == 0;
        Step2.IsVisible = _step == 1;
        Step3.IsVisible = _step == 2;
        BackBtn.IsVisible = _step > 0;
        SkipBtn.IsVisible = _step < LastStep;

        StepText.Text = Loc.T("wiz.step", _step + 1, LastStep + 1).ToUpperInvariant();
        NextBtn.Content = Loc.T(_step == LastStep ? "wiz.finish" : "wiz.next");

        Dot1.Classes.Set("on", _step == 0);
        Dot2.Classes.Set("on", _step == 1);
        Dot3.Classes.Set("on", _step == 2);

        SumLang.Text = Loc.Instance.Languages.FirstOrDefault(l => l.Code == Loc.Instance.Code)?.Name ?? Loc.Instance.Code;
        SumAssoc.Text = Loc.T(AssocCheck.IsChecked == true ? "wiz.yes" : "wiz.no");
    }

    private void OnBack(object? sender, RoutedEventArgs e)
    {
        if (_step > 0) _step--;
        Refresh();
    }

    private void OnNext(object? sender, RoutedEventArgs e)
    {
        if (_step < LastStep)
        {
            _step++;
            Refresh();
            return;
        }

        if (AssocCheck.IsChecked == true)
        {
            try { Stilo.Office.App.Systems.FileAssociations.Install(); }
            catch (Exception ex) { Console.Error.WriteLine("[Stilo.Office] Associazioni dal wizard: " + ex.Message); }
        }
        Close();
    }

    private void OnSkip(object? sender, RoutedEventArgs e) => Close();
}
