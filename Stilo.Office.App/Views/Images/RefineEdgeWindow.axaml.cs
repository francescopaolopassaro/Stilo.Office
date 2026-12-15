using Avalonia.Controls;
using Avalonia.Interactivity;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Seleziona e maschera: leviga, sposta il bordo, sfuma e contrasta la selezione con anteprima dal vivo.</summary>
public sealed partial class RefineEdgeWindow : Window
{
    private readonly ImageDoc _doc;
    private readonly byte[] _base;

    public RefineEdgeWindow() : this(new ImageDoc(1, 1, true)) { }

    public RefineEdgeWindow(ImageDoc doc)
    {
        InitializeComponent();
        _doc = doc; _base = (byte[]?)doc.SelectionMask?.Clone() ?? [];
        foreach (var o in new[] { SmoothOpt, ShiftOpt, FeatherOpt, ContrastOpt }) o.ValueChanged += _ => Apply(false);
    }

    private void Apply(bool commit)
    {
        if (_base.Length == 0) return;
        _doc.RefineSelection(_base, (int)SmoothOpt.Value, (int)ShiftOpt.Value, (int)FeatherOpt.Value, (int)ContrastOpt.Value, commit);
    }

    private void OnOk(object? sender, RoutedEventArgs e) { Apply(true); Close(true); }
    private void OnCancel(object? sender, RoutedEventArgs e) { if (_base.Length > 0) _doc.RefineSelection(_base, 0, 0, 0, 0, false); Close(false); }
}
