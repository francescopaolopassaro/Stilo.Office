using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Stilo.Office.App.Views;

/// <summary>Finestra di errore con titolo e dettaglio, nello stile dell'app (sostituisce i messaggi scritti solo sulla console).</summary>
public partial class ErrorWindow : Window
{
    public ErrorWindow() => InitializeComponent();

    public ErrorWindow(string title, string head, string detail) : this()
    {
        Title = title; HeadText.Text = head; BodyText.Text = detail;
    }

    private void OnOk(object? sender, RoutedEventArgs e) => Close();
}
