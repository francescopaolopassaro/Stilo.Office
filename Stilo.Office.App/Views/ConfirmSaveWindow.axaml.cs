using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Stilo.Office.App.Views;

/// <summary>Esito della conferma di chiusura di un documento modificato.</summary>
public enum ConfirmSaveChoice
{
    /// <summary>Annulla la chiusura (default anche se si chiude la finestra con la X).</summary>
    Cancel = 0,
    Save = 1,
    Discard = 2,
}

/// <summary>
/// Dialogo "Salva le modifiche?" mostrato quando si chiude una tab (o la finestra) con
/// modifiche non salvate: Salva / Non salvare / Annulla.
/// </summary>
public partial class ConfirmSaveWindow : Window
{
    public ConfirmSaveWindow()
    {
        InitializeComponent();
    }

    /// <summary>Testo del dialogo (di default chiede di salvare il documento indicato).</summary>
    public string Message
    {
        get => MessageText.Text;
        set => MessageText.Text = value;
    }

    private void OnSave(object? sender, RoutedEventArgs e) => Close(ConfirmSaveChoice.Save);

    private void OnDiscard(object? sender, RoutedEventArgs e) => Close(ConfirmSaveChoice.Discard);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(ConfirmSaveChoice.Cancel);
}
