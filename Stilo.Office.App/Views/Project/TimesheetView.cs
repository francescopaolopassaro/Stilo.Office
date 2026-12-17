using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Consuntivo mensile di una persona: a sinistra le attività del progetto, a destra le ore di ogni giorno, modificabili direttamente.</summary>
public sealed class TimesheetView : UserControl
{
    private const double RowH = 36, CellW = 46, LeftW = 320;
    private readonly ProjectPlan _plan;
    private readonly ProjectResource _res;
    private int _year, _month;
    private TsReport _rep = null!;
    private readonly StackPanel _tiles = new();
    private readonly List<(TsLine Line, TextBlock Actual, TextBlock Variance)> _lineTotals = new();
    private readonly List<TextBlock> _dayTotals = new();
    private readonly Grid _root = new() { RowDefinitions = new RowDefinitions("Auto,Auto,*"), Background = PUi.Bg };
    private readonly TextBlock _monthText = new() { FontSize = 16, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, MinWidth = 150, TextAlignment = TextAlignment.Center };

    public event Action? Back;
    /// <summary>Le ore sono cambiate: il progetto va salvato.</summary>
    public event Action? Changed;
    public event Action<string>? Notice;

    public TimesheetView(ProjectPlan plan, ProjectResource res)
    {
        _plan = plan; _res = res;
        _year = plan.Today.Year; _month = plan.Today.Month;
        Content = _root;
        Rebuild();
    }

    private static string Hrs(double v) => v.ToString("0.##", PUi.Culture);

    private void Rebuild()
    {
        _rep = Timesheet.Build(_plan, _year, _month, _res.Id);
        _lineTotals.Clear(); _dayTotals.Clear();
        _root.Children.Clear();
        _monthText.Text = new DateTime(_year, _month, 1).ToString("MMMM yyyy", PUi.Culture);

        // ── intestazione ──
        var head = new DockPanel { Margin = new Thickness(22, 14, 22, 6) };
        var back = new Button { Content = "← " + Loc.T("prj.ts.back"), Padding = new Thickness(12, 5) };
        back.Click += (_, _) => Back?.Invoke();
        DockPanel.SetDock(back, Dock.Left); head.Children.Add(back);

        var export = new Button { Content = Loc.T("prj.ts.export"), Padding = new Thickness(12, 5), Background = PUi.Accent, Foreground = Brushes.White };
        var fly = new MenuFlyout();
        foreach (var team in new[] { false, true })
        {
            if (team) fly.Items.Add(new Separator());
            foreach (var (id, _) in TimesheetExport.Formats)
            {
                var f = id; var t = team;
                var mi = new MenuItem { Header = Loc.T("prj.ts.format." + id) + " — " + Loc.T(team ? "prj.ts.scopeTeam" : "prj.ts.scopePerson") };
                mi.Click += (_, _) => Export(f, t);
                fly.Items.Add(mi);
            }
        }
        export.Flyout = fly;
        DockPanel.SetDock(export, Dock.Right); head.Children.Add(export);

        var fill = new Button { Content = Loc.T("prj.ts.fillPlan"), Padding = new Thickness(12, 5), Margin = new Thickness(0, 0, 8, 0) };
        fill.Click += (_, _) => FillFromPlan();
        DockPanel.SetDock(fill, Dock.Right); head.Children.Add(fill);

        var prev = new Button { Content = "‹", Padding = new Thickness(12, 3), FontSize = 18 }; prev.Click += (_, _) => Shift(-1);
        var next = new Button { Content = "›", Padding = new Thickness(12, 3), FontSize = 18 }; next.Click += (_, _) => Shift(1);
        var who = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        who.Children.Add(new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = PUi.Avatar(_res.Id), Child = new TextBlock { Text = _res.Initials, Foreground = Brushes.White, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
        who.Children.Add(new TextBlock { Text = _res.Name, FontSize = 20, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        who.Children.Add(prev); who.Children.Add(_monthText); who.Children.Add(next);
        head.Children.Add(who);
        _root.Children.Add(head);

        // ── totali ──
        _tiles.Children.Clear();
        var tiles = new WrapPanel { Margin = new Thickness(22, 2, 22, 4) };
        tiles.Children.Add(PTable.Tile(Loc.T("prj.ts.planned"), Hrs(_rep.PlannedTotal) + " " + Loc.T("prj.unit.hour")));
        tiles.Children.Add(PTable.Tile(Loc.T("prj.ts.actual"), Hrs(_rep.ActualTotal) + " " + Loc.T("prj.unit.hour"), PUi.Accent));
        var diff = _rep.ActualTotal - _rep.PlannedTotal;
        tiles.Children.Add(PTable.Tile(Loc.T("prj.ts.variance"), (diff > 0 ? "+" : "") + Hrs(diff) + " " + Loc.T("prj.unit.hour"), diff > 0 ? PUi.Crit : PUi.Ink));
        tiles.Children.Add(PTable.Tile(Loc.T("prj.ts.cost"), _plan.Money(_rep.Cost, 2), null, Loc.T("prj.ts.rate", _plan.Money(_plan.RateOf(_res), 2))));
        Grid.SetRow(tiles, 1); _root.Children.Add(tiles);

        // ── corpo ──
        if (_rep.Lines.Count == 0)
        {
            var empty = PTable.Empty("prj.ts.none"); empty.Margin = new Thickness(26, 14);
            Grid.SetRow(empty, 2); _root.Children.Add(empty);
            return;
        }
        var left = new StackPanel { Width = LeftW };
        var days = new StackPanel();
        left.Children.Add(HeaderLeft());
        days.Children.Add(HeaderDays());
        left.Children.Add(new Border { Height = RowH, Background = PUi.HeaderBg, Padding = new Thickness(16, 0), Child = new TextBlock { Text = _plan.Name, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis } });
        days.Children.Add(new Border { Height = RowH, Background = PUi.HeaderBg });
        foreach (var l in _rep.Lines)
        {
            var name = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Height = RowH, Margin = new Thickness(26, 0, 12, 0) };
            name.Children.Add(new TextBlock { Text = l.Task.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 13 });
            var actual = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            var variance = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            var tot = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { actual, new TextBlock { Text = "/ " + Hrs(l.PlannedTotal), FontSize = 12, Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center }, variance } };
            Grid.SetColumn(tot, 1); name.Children.Add(tot);
            left.Children.Add(new Border { Child = name, BorderBrush = PUi.LineSoft, BorderThickness = new Thickness(0, 0, 0, 1) });
            _lineTotals.Add((l, actual, variance));
            days.Children.Add(DayRow(l));
        }
        left.Children.Add(new Border { Height = RowH, Background = PUi.HeaderBg, Padding = new Thickness(16, 0), Child = new TextBlock { Text = Loc.T("prj.ts.dayTotal"), FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center } });
        var totalsRow = new StackPanel { Orientation = Orientation.Horizontal, Background = PUi.HeaderBg };
        for (var i = 0; i < _rep.Days; i++)
        {
            var tb = new TextBlock { Width = CellW, TextAlignment = TextAlignment.Center, FontWeight = FontWeight.SemiBold, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            _dayTotals.Add(tb);
            totalsRow.Children.Add(new Border { Width = CellW, Height = RowH, Child = tb });
        }
        days.Children.Add(totalsRow);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(22, 8, 22, 22) };
        grid.Children.Add(left);
        var hs = new ScrollViewer { Content = days, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Grid.SetColumn(hs, 1); grid.Children.Add(hs);
        var body = new ScrollViewer { Content = grid };
        Grid.SetRow(body, 2); _root.Children.Add(body);
        UpdateTotals();
    }

    private Control HeaderLeft() => new Border { Height = RowH + 10, Padding = new Thickness(16, 0), BorderBrush = PUi.Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = new TextBlock { Text = Loc.T("prj.ts.tasks"), FontWeight = FontWeight.SemiBold, Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center } };

    private Control HeaderDays()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < _rep.Days; i++)
        {
            var d = _rep.Day(i);
            var off = !_plan.Calendar.IsWorking(d);
            var isToday = d.Date == DateTime.Today;
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            s.Children.Add(new TextBlock { Text = d.ToString("ddd", PUi.Culture).TrimEnd('.').ToUpperInvariant()[..Math.Min(3, d.ToString("ddd", PUi.Culture).TrimEnd('.').Length)], FontSize = 9.5, Foreground = PUi.Muted, HorizontalAlignment = HorizontalAlignment.Center });
            s.Children.Add(new TextBlock { Text = (i + 1).ToString(), FontSize = 13, FontWeight = isToday ? FontWeight.Bold : FontWeight.SemiBold, Foreground = isToday ? PUi.Accent : off ? PUi.Muted : PUi.Ink, HorizontalAlignment = HorizontalAlignment.Center });
            row.Children.Add(new Border { Width = CellW, Height = RowH + 10, Child = s, BorderBrush = isToday ? PUi.Accent : PUi.Line, BorderThickness = new Thickness(0, 0, 0, isToday ? 3 : 1), Background = off ? PUi.HeaderBg : Brushes.Transparent });
        }
        return row;
    }

    private Control DayRow(TsLine l)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < _rep.Days; i++)
        {
            var idx = i; var d = _rep.Day(i);
            var absence = _plan.Absences.FirstOrDefault(a => a.ResourceId == _res.Id && a.Covers(d));
            var off = !_plan.Calendar.IsWorking(d);
            var box = new TextBox
            {
                Width = CellW, Height = RowH, Padding = new Thickness(0, 8), TextAlignment = TextAlignment.Center, BorderThickness = new Thickness(0, 0, 1, 1), BorderBrush = PUi.LineSoft, CornerRadius = new CornerRadius(0),
                Text = l.Actual[i] > 0 ? Hrs(l.Actual[i]) : "", Watermark = l.Planned[i] > 0 ? Hrs(l.Planned[i]) : "", FontSize = 13, MinHeight = 0,
                Background = absence != null ? PUi.Br("#FBE4E0") : off ? PUi.HeaderBg : Brushes.White,
            };
            if (absence != null) ToolTip.SetTip(box, Loc.T("prj.absence." + absence.Kind.ToString().ToLowerInvariant()));
            void Commit()
            {
                var raw = (box.Text ?? "").Trim().Replace(',', '.');
                double v = 0;
                if (raw.Length > 0 && !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { box.Text = l.Actual[idx] > 0 ? Hrs(l.Actual[idx]) : ""; return; }
                v = Math.Round(Math.Clamp(v, 0, 24), 2);
                if (Math.Abs(v - l.Actual[idx]) < 1e-9) { box.Text = v > 0 ? Hrs(v) : ""; return; }
                Timesheet.Set(_plan, _res.Id, l.Task.Id, d, v);
                l.Actual[idx] = v;
                box.Text = v > 0 ? Hrs(v) : "";
                UpdateTotals();
                Changed?.Invoke();
            }
            box.LostFocus += (_, _) => Commit();
            box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); e.Handled = true; } };
            row.Children.Add(box);
        }
        return new Border { Child = row, Height = RowH };
    }

    private void UpdateTotals()
    {
        foreach (var (l, actual, variance) in _lineTotals)
        {
            actual.Text = Hrs(l.ActualTotal);
            var v = l.Variance;
            variance.Text = v == 0 ? "" : "(" + (v > 0 ? "+" : "") + Hrs(v) + ")";
            variance.Foreground = v > 0 ? PUi.Crit : PUi.Muted;
        }
        var totals = _rep.DayTotals();
        for (var i = 0; i < _dayTotals.Count; i++)
        {
            _dayTotals[i].Text = totals[i] > 0 ? Hrs(totals[i]) : "";
            _dayTotals[i].Foreground = totals[i] > _rep.HoursPerDay + 1e-9 ? PUi.Crit : PUi.Ink;
            ToolTip.SetTip(_dayTotals[i], totals[i] > _rep.HoursPerDay + 1e-9 ? Loc.T("prj.ts.overDay", Hrs(_rep.HoursPerDay)) : null);
        }
        // tiles are rebuilt cheaply: they live in the second row
        if (_root.Children.Count > 1 && _root.Children[1] is WrapPanel w)
        {
            w.Children.Clear();
            var diff = _rep.ActualTotal - _rep.PlannedTotal;
            w.Children.Add(PTable.Tile(Loc.T("prj.ts.planned"), Hrs(_rep.PlannedTotal) + " " + Loc.T("prj.unit.hour")));
            w.Children.Add(PTable.Tile(Loc.T("prj.ts.actual"), Hrs(_rep.ActualTotal) + " " + Loc.T("prj.unit.hour"), PUi.Accent));
            w.Children.Add(PTable.Tile(Loc.T("prj.ts.variance"), (diff > 0 ? "+" : "") + Hrs(diff) + " " + Loc.T("prj.unit.hour"), diff > 0 ? PUi.Crit : PUi.Ink));
            w.Children.Add(PTable.Tile(Loc.T("prj.ts.cost"), _plan.Money(_rep.Cost, 2), null, Loc.T("prj.ts.rate", _plan.Money(_plan.RateOf(_res), 2))));
        }
    }

    private void Shift(int delta)
    {
        var d = new DateTime(_year, _month, 1).AddMonths(delta);
        _year = d.Year; _month = d.Month;
        Rebuild();
    }

    /// <summary>Copia le ore pianificate nei giorni già trascorsi del mese in cui non è stato scritto nulla.</summary>
    private void FillFromPlan()
    {
        var n = 0;
        foreach (var l in _rep.Lines)
            for (var i = 0; i < _rep.Days; i++)
                if (l.Actual[i] <= 0 && l.Planned[i] > 0 && _rep.Day(i).Date <= _plan.Today) { Timesheet.Set(_plan, _res.Id, l.Task.Id, _rep.Day(i), l.Planned[i]); n++; }
        if (n > 0) { Rebuild(); Changed?.Invoke(); }
        Notice?.Invoke(Loc.T("prj.ts.filled", n));
    }

    private async void Export(string format, bool team)
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var ext = TimesheetExport.Formats.First(f => f.Id == format).Extension;
        var report = team ? Timesheet.Build(_plan, _year, _month) : _rep;
        var file = await top.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            SuggestedFileName = $"{Loc.T("prj.ts.fileName")}-{(team ? Loc.T("prj.ts.scopeTeam") : _res.Name)}-{_year}-{_month:00}{ext}".Replace(' ', '_'),
            DefaultExtension = ext.TrimStart('.'),
            FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType(Loc.T("prj.ts.format." + format)) { Patterns = ["*" + ext] }],
        });
        if (file == null) return;
        try
        {
            using var veil = StiloBusy.Show(this, Loc.T("prj.busy.export"));
            var bytes = await Task.Run(() => TimesheetExport.Export(report, format, k => Loc.T("prj." + k)));
            await using var s = await file.OpenWriteAsync();
            s.SetLength(0);
            await s.WriteAsync(bytes);
            Notice?.Invoke(Loc.T("prj.export.done", file.Name));
        }
        catch (Exception ex) { Notice?.Invoke(Loc.T("prj.export.err", ex.Message)); }
    }
}
