using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Pannello Tracciati: elenco, creazione, conversioni da/verso selezione, riempimento, contorno, maschera vettoriale, ritaglio, livello forma.</summary>
public sealed class PathsPanel : StackPanel
{
    private readonly ImageDoc _doc; private readonly ListBox _list = new() { MinHeight = 110, MaxHeight = 220 };
    private readonly Func<(byte r, byte g, byte b)> _color; private readonly Func<double> _size; private readonly Action<VectorPath?> _edit;
    private readonly Func<VectorPath?> _current;
    private bool _busy;

    public PathsPanel(ImageDoc doc, Func<(byte r, byte g, byte b)> color, Func<double> size, Func<VectorPath?> current, Action<VectorPath?> edit)
    {
        _doc = doc; _color = color; _size = size; _current = current; _edit = edit; Spacing = 8;
        Children.Add(_list);
        _list.SelectionChanged += (_, _) => { if (!_busy && Selected is { } p) _edit(p); };
        Add("img.paths.new", () => { var p = new VectorPath { Name = Loc.T("img.path.name") + " " + (_doc.Paths.Count + 1) }; _doc.Checkpoint("path.edit"); _doc.Paths.Add(p); _edit(p); Refresh(p); });
        Add("img.paths.dup", () => { if (Selected is { } s) { var c = s.Clone(); c.Name = s.Name + " 2"; _doc.Checkpoint("path.edit"); _doc.Paths.Add(c); Refresh(c); } });
        Add("img.paths.rename", async () =>
        {
            if (Selected is not { } s || TopLevel.GetTopLevel(this) is not Window w) return;
            var n = await ExtraDialogs.AskTextAsync(w, Loc.T("img.paths.rename"), Loc.T("img.comp.name"), s.Name);
            if (n is not null) { _doc.Checkpoint("path.edit"); if (_doc.ClipPathName == s.Name) _doc.ClipPathName = n; s.Name = n; Refresh(s); }
        });
        Add("img.paths.delete", () => { if (Selected is { } s) { _doc.Checkpoint("path.edit"); _doc.Paths.Remove(s); if (_doc.ClipPathName == s.Name) _doc.ClipPathName = null; _edit(_doc.Paths.LastOrDefault()); Refresh(_doc.Paths.LastOrDefault()); } });
        Children.Add(new Separator());
        Add("img.paths.fromsel", () => { if (_doc.SelectionToCurvePath() is { } p) { p.Name = Loc.T("img.path.name") + " " + (_doc.Paths.Count + 1); _doc.Checkpoint("path.edit"); _doc.Paths.Add(p); _edit(p); Refresh(p); } });
        Add("img.paths.tosel", () => { if (Selected is { IsEmpty: false } s) _doc.PathToSelection(s); });
        Add("img.paths.fill", () => { if (Selected is { IsEmpty: false } s) { var c = _color(); _doc.FillPath(s, c.r, c.g, c.b); } });
        Add("img.paths.stroke", () => { if (Selected is { IsEmpty: false } s) { var c = _color(); _doc.StrokePath(s, _size(), c.r, c.g, c.b); } });
        Children.Add(new Separator());
        Add("img.paths.vmask", () => { if (Selected is { } s) _doc.ApplyVectorMask(_doc.Active, s); });
        Add("img.paths.vmask.refresh", () => _doc.RefreshVectorMask(_doc.Active));
        Add("img.paths.clip", () => { if (Selected is { } s) { _doc.ClipPathName = _doc.ClipPathName == s.Name ? null : s.Name; Refresh(s); } });
        Add("img.paths.updateshape", () => { var l = _doc.Active; if (Selected is { IsEmpty: false } s && ImageDoc.ReadShape(l) is { } sh) _doc.UpdateShapeLayer(l, s, sh.fill, sh.stroke, sh.width); });
        Add("img.paths.shape", async () =>
        {
            if (Selected is not { IsEmpty: false } s || TopLevel.GetTopLevel(this) is not Window w) return;
            var c = _color(); var l = _doc.AddShapeLayer(s, c, null, 0); await ExtraDialogs.EditShapeAsync(w, _doc, l);
        });
        var note = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.7 }; _clipNote = note; Children.Add(note);
        doc.Changed += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => Refresh(_current()));
        Refresh(_current());
    }

    private readonly TextBlock? _clipNote;

    private VectorPath? Selected => _list.SelectedIndex >= 0 && _list.SelectedIndex < _doc.Paths.Count ? _doc.Paths[_list.SelectedIndex] : null;

    private void Add(string key, Action act)
    {
        var b = new Button { Content = Loc.T(key), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
        b.Classes.Add("dlg"); b.Click += (_, _) => act(); Children.Add(b);
    }

    public void Refresh(VectorPath? select)
    {
        _busy = true;
        _list.ItemsSource = _doc.Paths.Select(p => p.Name == _doc.ClipPathName ? p.Name + "  ✂" : p.Name).ToList();
        _list.SelectedIndex = select is null ? -1 : _doc.Paths.IndexOf(select);
        if (_clipNote is not null) _clipNote.Text = _doc.ClipPathName is { } n ? string.Format(Loc.T("img.paths.clipnote"), n) : "";
        _busy = false;
    }
}
