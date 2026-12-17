using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Allegati di una decisione, specifica o runbook. I file Office si aprono nel modulo Stilo giusto; si può anche creare un documento nuovo.</summary>
internal sealed class AttachmentsWindow : Window
{
    private const string W = "150,*,2*,300";
    private readonly List<Attachment> _list;
    private readonly StackPanel _rows = new();
    private readonly TextBlock _hint = new() { FontSize = 12, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap };
    public event Action? Changed;

    public AttachmentsWindow(string title, List<Attachment> list)
    {
        _list = list;
        Title = Loc.T("prj.att.title") + " – " + title;
        Width = 980; Height = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = PUi.Bg;

        var attach = new Button { Content = Loc.T("prj.att.attach"), Background = PUi.Accent, Foreground = Brushes.White, Padding = new Thickness(14, 6) };
        attach.Click += async (_, _) => await AttachAsync();
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { attach, new TextBlock { Text = Loc.T("prj.att.createNew"), Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), FontSize = 12.5 } } };
        foreach (var (key, mod) in new[] { ("prj.att.new.writer", OfficeModule.Writer), ("prj.att.new.calc", OfficeModule.Calc), ("prj.att.new.diagrams", OfficeModule.Diagrams), ("prj.att.new.slides", OfficeModule.Presentations) })
        {
            var m = mod; var b = new Button { Content = Loc.T(key), Padding = new Thickness(12, 6) };
            b.Click += (_, _) => { ProjectActions.NewIn?.Invoke(m); _hint.Text = Loc.T("prj.att.newHint"); };
            bar.Children.Add(b);
        }
        var close = new Button { Content = Loc.T("prj.docs.close"), Padding = new Thickness(16, 6), HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => Close(true);
        var root = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(close, Dock.Bottom); root.Children.Add(close);
        DockPanel.SetDock(_hint, Dock.Bottom); _hint.Margin = new Thickness(0, 8); root.Children.Add(_hint);
        DockPanel.SetDock(bar, Dock.Top); bar.Margin = new Thickness(0, 0, 0, 10); root.Children.Add(bar);
        root.Children.Add(new ScrollViewer { Content = _rows });
        Content = root;
        Reload();
    }

    /// <summary>Etichetta del modulo che apre il file, per mostrare l'integrazione.</summary>
    internal static string ModuleLabel(string path)
    {
        var m = FileFormats.ModuleOf(path);
        return FileFormats.IsSupported(path) && m != OfficeModule.Home ? Loc.T("prj.att.in." + m.ToString().ToLowerInvariant()) : Loc.T("prj.att.external");
    }

    private void Reload()
    {
        _rows.Children.Clear();
        _rows.Children.Add(PTable.Row(W, true, [Loc.T("prj.att.opensIn"), Loc.T("prj.att.name"), Loc.T("prj.att.file")], null));
        foreach (var a in _list.ToList())
        {
            var missing = !File.Exists(a.Path);
            var file = new TextBlock { Text = a.Path + (missing ? "  ⚠ " + Loc.T("prj.att.missing") : ""), FontSize = 12, Foreground = missing ? PUi.Crit : PUi.Muted, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            _rows.Children.Add(PTable.Row(W, false, [ModuleLabel(a.Path), a.Name, file, ""],
                PTable.Actions(("prj.att.open", () => OpenIt(a), false), ("prj.att.rename", () => Rename(a), false), ("prj.att.remove", () => { _list.Remove(a); Reload(); Changed?.Invoke(); }, true))));
        }
        if (_list.Count == 0) _rows.Children.Add(PTable.Empty("prj.att.none"));
    }

    private async Task AttachAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true, Title = Loc.T("prj.att.attach") });
        foreach (var f in files)
        {
            var path = f.TryGetLocalPath(); if (path == null) continue;
            if (_list.Any(a => string.Equals(a.Path, path, StringComparison.OrdinalIgnoreCase))) continue;
            _list.Add(new Attachment { Name = Path.GetFileName(path), Path = path });
        }
        Reload(); Changed?.Invoke();
    }

    private void OpenIt(Attachment a)
    {
        if (!File.Exists(a.Path)) { _hint.Text = Loc.T("prj.att.missing"); return; }
        if (FileFormats.IsSupported(a.Path) && ProjectActions.OpenInApp?.Invoke(a.Path) == true) { Close(true); return; }
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(a.Path) { UseShellExecute = true }); }
        catch (Exception ex) { _hint.Text = ex.Message; }
    }

    private async void Rename(Attachment a)
    {
        var f = new FieldsWindow("prj.att.rename", [
            new Field { Label = "prj.att.name", Kind = FieldKind.Text, Required = true, Get = () => a.Name, Set = v => a.Name = (string)v! },
            new Field { Label = "prj.x.notes", Kind = FieldKind.Multiline, Height = 60, Get = () => a.Note, Set = v => a.Note = string.IsNullOrWhiteSpace((string?)v) ? null : (string)v! },
        ]);
        if (await PTable.Show(this, f)) { Reload(); Changed?.Invoke(); }
    }
}
