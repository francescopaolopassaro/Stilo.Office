using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views;

/// <summary>Wizard "Nuovo documento": sceglie il modulo (Writer / Calc / Presentazioni / Pdf).</summary>
public partial class NewDocumentWindow : Window
{
    public NewDocumentWindow()
    {
        InitializeComponent();
    }

    private void OnCardClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: string name }) return;
        if (Enum.TryParse<OfficeModule>(name, out var module) && module != OfficeModule.Home)
        {
            Close(module);
        }
        else
        {
            Close(null);
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
