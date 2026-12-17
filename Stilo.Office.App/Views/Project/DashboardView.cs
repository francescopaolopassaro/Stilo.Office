using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Un grafico disegnato a mano dentro una scheda con titolo.</summary>
internal sealed class ChartControl : Control
{
    public string Title = "";
    public Action<DrawingContext, Rect>? Painter;
    public static readonly string[] Palette = ["#2F7D3E", "#1F6FD6", "#D9822B", "#7C3AED", "#0E7490", "#BE185D", "#B45309", "#64748B", "#4D7C0F"];

    public override void Render(DrawingContext dc)
    {
        var r = new Rect(0, 0, Bounds.Width, Bounds.Height);
        dc.DrawRectangle(PUi.Bg, new Pen(PUi.Line, 1), r.Deflate(0.5), 8, 8);
        var t = PUi.Text(Title, 14, PUi.Ink, FontWeight.SemiBold, r.Width - 32);
        dc.DrawText(t, new Point(16, 12));
        Painter?.Invoke(dc, new Rect(16, 44, Math.Max(10, r.Width - 32), Math.Max(10, r.Height - 60)));
    }

    // ── pittori ──

    private static StreamGeometry Wedge(Point c, double ro, double ri, double a0, double a1)
    {
        var g = new StreamGeometry();
        using var ctx = g.Open();
        Point P(double rad, double a) => new(c.X + rad * Math.Cos(a), c.Y + rad * Math.Sin(a));
        var steps = Math.Max(2, (int)Math.Ceiling((a1 - a0) / (Math.PI / 60)));
        ctx.BeginFigure(P(ro, a0), true);
        for (var i = 1; i <= steps; i++) ctx.LineTo(P(ro, a0 + (a1 - a0) * i / steps));
        for (var i = steps; i >= 0; i--) ctx.LineTo(P(ri, a0 + (a1 - a0) * i / steps));
        ctx.EndFigure(true);
        return g;
    }

    public static Action<DrawingContext, Rect> Donut(IReadOnlyList<(string Label, double Value, IBrush Color)> slices, string center, Func<double, string> fmt)
    {
        return (dc, r) =>
        {
            var total = slices.Sum(s => s.Value);
            var size = Math.Min(r.Height, r.Width * 0.5);
            var c = new Point(r.X + size / 2, r.Y + r.Height / 2);
            if (total <= 0)
            {
                dc.DrawEllipse(null, new Pen(PUi.Line, 18), c, size / 2 - 9, size / 2 - 9);
            }
            else
            {
                var a = -Math.PI / 2;
                foreach (var s in slices.Where(s => s.Value > 0))
                {
                    var sweep = s.Value / total * Math.PI * 2;
                    if (sweep >= Math.PI * 2 - 1e-6) { dc.DrawEllipse(null, new Pen(s.Color, size * 0.2), c, size * 0.4, size * 0.4); break; }
                    dc.DrawGeometry(s.Color, null, Wedge(c, size / 2, size * 0.30, a, a + sweep - 0.012));
                    a += sweep;
                }
            }
            var ct = PUi.Text(center, 18, PUi.Ink, FontWeight.SemiBold, size * 0.55);
            dc.DrawText(ct, new Point(c.X - ct.Width / 2, c.Y - ct.Height / 2));
            var y = r.Y + Math.Max(0, (r.Height - slices.Count * 24) / 2);
            var lx = r.X + size + 24;
            foreach (var s in slices)
            {
                dc.DrawRectangle(s.Color, null, new Rect(lx, y + 4, 11, 11), 2, 2);
                dc.DrawText(PUi.Text(s.Label, 12.5, PUi.Ink, FontWeight.Normal, Math.Max(40, r.Right - lx - 100)), new Point(lx + 18, y));
                var v = PUi.Text(fmt(s.Value) + (total > 0 ? "  " + (s.Value / total * 100).ToString("0", PUi.Culture) + "%" : ""), 12, PUi.Muted);
                dc.DrawText(v, new Point(r.Right - v.Width, y + 1));
                y += 24;
            }
        };
    }

    public static Action<DrawingContext, Rect> Bars(IReadOnlyList<(string Label, double Value, IBrush Color)> bars, Func<double, string> fmt, bool vertical)
    {
        return (dc, r) =>
        {
            if (bars.Count == 0) return;
            var max = Math.Max(1e-9, bars.Max(b => b.Value));
            if (vertical)
            {
                var plot = new Rect(r.X, r.Y + 8, r.Width, r.Height - 32);
                for (var g = 0; g <= 4; g++) dc.DrawLine(new Pen(PUi.LineSoft, 1), new Point(plot.X, plot.Bottom - plot.Height * g / 4), new Point(plot.Right, plot.Bottom - plot.Height * g / 4));
                var w = plot.Width / bars.Count;
                for (var i = 0; i < bars.Count; i++)
                {
                    var h = plot.Height * bars[i].Value / max;
                    var x = plot.X + i * w + w * 0.18;
                    dc.DrawRectangle(bars[i].Color, null, new Rect(x, plot.Bottom - h, w * 0.64, h), 3, 3);
                    var l = PUi.Text(bars[i].Label, 11, PUi.Muted, FontWeight.Normal, w);
                    dc.DrawText(l, new Point(plot.X + i * w + (w - l.Width) / 2, plot.Bottom + 6));
                    if (w > 56) { var v = PUi.Text(fmt(bars[i].Value), 10.5, PUi.Ink, FontWeight.SemiBold, w); dc.DrawText(v, new Point(plot.X + i * w + (w - v.Width) / 2, plot.Bottom - h - 15)); }
                }
            }
            else
            {
                var rowH = Math.Min(34, r.Height / bars.Count);
                var lw = Math.Min(150, r.Width * 0.33);
                for (var i = 0; i < bars.Count && (i + 1) * rowH <= r.Height + 1; i++)
                {
                    var y = r.Y + i * rowH;
                    dc.DrawText(PUi.Text(bars[i].Label, 12.5, PUi.Ink, FontWeight.Normal, lw - 8), new Point(r.X, y + rowH / 2 - 9));
                    var v = PUi.Text(fmt(bars[i].Value), 11.5, PUi.Muted);
                    var bw = Math.Max(0, (r.Width - lw - v.Width - 12) * bars[i].Value / max);
                    dc.DrawRectangle(bars[i].Color, null, new Rect(r.X + lw, y + rowH / 2 - 8, Math.Max(2, bw), 16), 3, 3);
                    dc.DrawText(v, new Point(r.X + lw + bw + 8, y + rowH / 2 - 8));
                }
            }
        };
    }

    public static Action<DrawingContext, Rect> SCurve(ProjectPlan p, List<SPoint> pts, Evm e)
    {
        return (dc, r) =>
        {
            if (pts.Count < 2) return;
            var plot = new Rect(r.X + 60, r.Y + 6, r.Width - 70, r.Height - 34);
            var t0 = pts[0].Date; var t1 = pts[^1].Date;
            var span = Math.Max(1, (t1 - t0).TotalDays);
            var top = Math.Max(new[] { pts.Max(x => x.Pv), e.Budget, e.Eac, e.Revenue }.Max(), 1) * 1.08;
            Point At(DateTime d, double v) => new(plot.X + plot.Width * Math.Clamp((d - t0).TotalDays / span, 0, 1), plot.Bottom - plot.Height * Math.Clamp(v / top, 0, 1));
            for (var g = 0; g <= 4; g++)
            {
                var y = plot.Bottom - plot.Height * g / 4;
                dc.DrawLine(new Pen(PUi.LineSoft, 1), new Point(plot.X, y), new Point(plot.Right, y));
                var l = PUi.Text(p.Money(top * g / 4), 10.5, PUi.Muted); dc.DrawText(l, new Point(plot.X - l.Width - 6, y - l.Height / 2));
            }
            var lab0 = PUi.Text(PUi.Date(t0), 10.5, PUi.Muted); dc.DrawText(lab0, new Point(plot.X, plot.Bottom + 6));
            var lab1 = PUi.Text(PUi.Date(t1), 10.5, PUi.Muted); dc.DrawText(lab1, new Point(plot.Right - lab1.Width, plot.Bottom + 6));
            if (e.Budget > 0) { var y = At(t0, e.Budget).Y; dc.DrawLine(new Pen(PUi.Br("#C0392B"), 1.5, new DashStyle([5, 4], 0)), new Point(plot.X, y), new Point(plot.Right, y)); dc.DrawText(PUi.Text(Loc.T("prj.costs.budget"), 10.5, PUi.Br("#C0392B")), new Point(plot.X + 4, y - 15)); }
            if (e.Revenue > 0) { var y = At(t0, e.Revenue).Y; dc.DrawLine(new Pen(PUi.Br("#1F6FD6"), 1.5, new DashStyle([2, 4], 0)), new Point(plot.X, y), new Point(plot.Right, y)); dc.DrawText(PUi.Text(Loc.T("prj.costs.revenue"), 10.5, PUi.Br("#1F6FD6")), new Point(plot.X + 4, y - 15)); }
            var fill = new StreamGeometry();
            using (var ctx = fill.Open())
            {
                ctx.BeginFigure(new Point(plot.X, plot.Bottom), true);
                foreach (var pt in pts) ctx.LineTo(At(pt.Date, pt.Pv));
                ctx.LineTo(new Point(plot.Right, plot.Bottom)); ctx.EndFigure(true);
            }
            dc.DrawGeometry(PUi.Br("#2F7D3E", 0.12), null, fill);
            var line = new StreamGeometry();
            using (var ctx = line.Open())
            {
                ctx.BeginFigure(At(pts[0].Date, pts[0].Pv), false);
                foreach (var pt in pts.Skip(1)) ctx.LineTo(At(pt.Date, pt.Pv));
                ctx.EndFigure(false);
            }
            dc.DrawGeometry(null, new Pen(PUi.Accent, 2.5), line);
            if (e.Date >= t0 && e.Date <= t1)
            {
                var x = At(e.Date, 0).X;
                dc.DrawLine(new Pen(PUi.Crit, 1.2), new Point(x, plot.Y), new Point(x, plot.Bottom));
                var evp = At(e.Date, e.Ev); var acp = At(e.Date, e.Ac); var pvp = At(e.Date, e.Pv);
                dc.DrawEllipse(Brushes.White, new Pen(PUi.Accent, 2), pvp, 4.5, 4.5);
                dc.DrawEllipse(PUi.Br("#1F6FD6"), null, evp, 5, 5);
                dc.DrawEllipse(PUi.Br("#D9822B"), null, acp, 5, 5);
            }
            var lx = plot.X + 90; var ly = plot.Bottom + 6;
            foreach (var (txt, col) in new[] { (Loc.T("prj.dash.pv"), PUi.Accent), (Loc.T("prj.dash.ev"), PUi.Br("#1F6FD6")), (Loc.T("prj.dash.ac"), PUi.Br("#D9822B")) })
            {
                dc.DrawEllipse(col, null, new Point(lx + 5, ly + 9), 5, 5);
                var l = PUi.Text(txt, 11, PUi.Muted); dc.DrawText(l, new Point(lx + 14, ly)); lx += l.Width + 34;
            }
        };
    }
}

/// <summary>Cruscotto del progetto: indicatori, avvisi (ritardi, soldi, persone) e grafici sull'economia.</summary>
public sealed class DashboardView : UserControl
{
    private readonly ProjectPlan _plan;
    private readonly StackPanel _host = new() { Spacing = 10, Margin = new Thickness(22, 8, 22, 28) };

    public DashboardView(ProjectPlan plan)
    {
        _plan = plan;
        Content = new ScrollViewer { Content = _host, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Reload();
    }

    private static IBrush Br(string hex) => PUi.Br(hex);

    private static string AlertText(Alert a)
    {
        var args = a.Args.Select(x => x is double d ? d.ToString("0.#", PUi.Culture) : x).ToArray();
        return Loc.T("prj.alert." + a.Code, args);
    }

    public void Reload()
    {
        _plan.Schedule();
        _host.Children.Clear();
        var e = Economics.Compute(_plan);
        var leaves = _plan.Tasks.Where(t => !t.IsSummary).ToList();
        var done = leaves.Count(t => t.IsComplete);
        var progress = leaves.Count == 0 ? 0 : leaves.Sum(t => t.PercentComplete) / leaves.Count;
        string M(double v) => _plan.Money(v);

        // ── indicatori ──
        var tiles = new WrapPanel();
        tiles.Children.Add(PTable.Tile(Loc.T("prj.dash.progress"), progress.ToString("0", PUi.Culture) + " %", null, Loc.T("prj.dash.tasksDone", done, leaves.Count)));
        tiles.Children.Add(PTable.Tile("SPI", e.Spi.ToString("0.00", PUi.Culture), e.Pv > 0 && e.Spi < 0.9 ? PUi.Crit : PUi.Accent, Loc.T("prj.dash.spiHint")));
        tiles.Children.Add(PTable.Tile("CPI", e.Cpi.ToString("0.00", PUi.Culture), e.Ac > 0 && e.Cpi < 0.9 ? PUi.Crit : PUi.Accent, Loc.T("prj.dash.cpiHint")));
        tiles.Children.Add(PTable.Tile(Loc.T("prj.costs.forecast"), M(e.Eac), _plan.Budget > 0 && e.Eac > _plan.Budget ? PUi.Crit : PUi.Ink, Loc.T("prj.dash.eacHint", M(e.Etc))));
        tiles.Children.Add(PTable.Tile(Loc.T("prj.dash.vac"), M(e.Vac), e.Vac < 0 ? PUi.Crit : PUi.Accent, Loc.T("prj.dash.vacHint")));
        if (_plan.Revenue > 0) tiles.Children.Add(PTable.Tile(Loc.T("prj.costs.margin"), e.ForecastMarginPct.ToString("0.#", PUi.Culture) + " %", e.ForecastMargin < 0 ? PUi.Crit : e.ForecastMarginPct < _plan.TargetMarginPct ? Br("#B45309") : PUi.Accent, M(e.ForecastMargin)));
        _host.Children.Add(tiles);

        // ── avvisi ──
        var alerts = Health.Analyze(_plan);
        _host.Children.Add(new TextBlock { Text = Loc.T("prj.dash.alerts") + (alerts.Count > 0 ? $"  ({alerts.Count})" : ""), FontSize = 18, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 4, 0, 2) });
        if (alerts.Count == 0) _host.Children.Add(new Border { Background = Br("#EAF5EC"), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10), Child = new TextBlock { Text = Loc.T("prj.dash.allGood"), Foreground = PUi.Accent, FontWeight = FontWeight.SemiBold } });
        var panel = new StackPanel { Spacing = 6 };
        foreach (var a in alerts.Take(12))
        {
            var col = a.Level switch { AlertLevel.Critical => "#C0392B", AlertLevel.Warning => "#D9822B", _ => "#64748B" };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("6,*") };
            row.Children.Add(new Border { Background = Br(col), CornerRadius = new CornerRadius(3) });
            var body = new StackPanel { Margin = new Thickness(12, 7), Spacing = 1 };
            body.Children.Add(new TextBlock { Text = Loc.T("prj.alert.level." + a.Level.ToString().ToLowerInvariant()), FontSize = 10.5, FontWeight = FontWeight.SemiBold, Foreground = Br(col) });
            body.Children.Add(new TextBlock { Text = AlertText(a), FontSize = 13, TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(body, 1); row.Children.Add(body);
            panel.Children.Add(new Border { Child = row, Background = Br(a.Level == AlertLevel.Critical ? "#FDF1EF" : a.Level == AlertLevel.Warning ? "#FEF6EC" : "#F4F6F8"), CornerRadius = new CornerRadius(6), ClipToBounds = true });
        }
        if (alerts.Count > 12) panel.Children.Add(new TextBlock { Text = Loc.T("prj.dash.more", alerts.Count - 12), Foreground = PUi.Muted, FontSize = 12 });
        _host.Children.Add(panel);

        // ── grafici ──
        _host.Children.Add(new TextBlock { Text = Loc.T("prj.dash.charts"), FontSize = 18, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 12, 0, 2) });
        var wrap = new WrapPanel();
        Control Card(string title, Action<DrawingContext, Rect> painter, double w = 560, double h = 300) =>
            new ChartControl { Title = title, Painter = painter, Width = w, Height = h, Margin = new Thickness(0, 0, 12, 12) };

        wrap.Children.Add(Card(Loc.T("prj.dash.scurve"), ChartControl.SCurve(_plan, Economics.SCurve(_plan), e), 700));

        var pal = ChartControl.Palette;
        var cats = Economics.ByCategory(_plan).Where(c => c.Value > 0).ToList();
        var slices = cats.Select((c, i) => (Loc.T("prj.cost." + c.Key), c.Value, (IBrush)Br(pal[i % pal.Length]))).ToList();
        wrap.Children.Add(Card(Loc.T("prj.dash.byCategory"), ChartControl.Donut(slices, M(cats.Sum(c => c.Value)), M), 560));

        var months = Economics.ByMonth(_plan);
        wrap.Children.Add(Card(Loc.T("prj.dash.byMonth"), ChartControl.Bars(months.Select(m => (m.Month.ToString("MMM yy", PUi.Culture), m.Value, (IBrush)PUi.Accent)).ToList(), M, true), 700));

        var late = leaves.Count(t => !t.IsComplete && t.DurationDays > 0 && t.Finish.Date < _plan.Today);
        var doing = leaves.Count(t => !t.IsComplete && t.PercentComplete > 0);
        var todo = leaves.Count(t => !t.IsComplete && t.PercentComplete <= 0);
        wrap.Children.Add(Card(Loc.T("prj.dash.status"), ChartControl.Donut(
            [(Loc.T("prj.board.todo"), todo, Br("#94A3B8")), (Loc.T("prj.board.doing"), doing, Br("#1F6FD6")), (Loc.T("prj.board.done"), done, (IBrush)PUi.Accent)],
            late > 0 ? Loc.T("prj.dash.lateCount", late) : Loc.T("prj.dash.noLate"), v => v.ToString("0")), 560));

        var byRes = _plan.TotalsByResource();
        wrap.Children.Add(Card(Loc.T("prj.dash.workload"), ChartControl.Bars(
            _plan.Resources.Select((r, i) => (r.Name, byRes[r.Id].Hours, (IBrush)Br(pal[i % pal.Length]))).ToList(), v => v.ToString("0", PUi.Culture) + " " + Loc.T("prj.unit.hour"), false), 700));

        var byRole = _plan.TotalsByRole().Where(x => x.Cost > 0).ToList();
        wrap.Children.Add(Card(Loc.T("prj.dash.costByRole"), ChartControl.Bars(
            byRole.Select((x, i) => (x.Role?.Name ?? Loc.T("prj.role.none"), x.Cost, (IBrush)Br(pal[i % pal.Length]))).ToList(), M, false), 560));

        var eco = new List<(string, double, IBrush)> { (Loc.T("prj.costs.plan"), e.Bac, Br("#64748B")), (Loc.T("prj.costs.forecast"), e.Eac, _plan.Budget > 0 && e.Eac > _plan.Budget ? PUi.Crit : PUi.Accent) };
        if (_plan.Budget > 0) eco.Insert(0, (Loc.T("prj.costs.budget"), _plan.Budget, Br("#D9822B")));
        if (_plan.Revenue > 0) eco.Add((Loc.T("prj.costs.revenue"), _plan.Revenue, Br("#1F6FD6")));
        wrap.Children.Add(Card(Loc.T("prj.dash.economics"), ChartControl.Bars(eco, M, true), 560));

        var fin = new[] { CostCategory.Cloud, CostCategory.Ai }.Select(c => (c, f: Economics.FinOps(_plan, c))).Where(x => x.f.Items > 0).ToList();
        var finBars = new List<(string, double, IBrush)>();
        foreach (var (c, f) in fin)
        {
            var n = Loc.T("prj.cost." + c.ToString().ToLowerInvariant());
            finBars.Add((n + " · " + Loc.T("prj.x.planned"), f.Planned, Br("#64748B")));
            finBars.Add((n + " · " + Loc.T("prj.x.forecast"), f.Forecast, f.OverCap ? PUi.Crit : PUi.Accent));
        }
        wrap.Children.Add(Card(Loc.T("prj.dash.finops"), ChartControl.Bars(finBars, M, false), 700));
        var prov = new[] { CostCategory.Cloud, CostCategory.Ai }.SelectMany(c => Economics.ByProvider(_plan, c).Select(x => (Name: string.IsNullOrEmpty(x.Provider) ? Loc.T("prj.finops.noProvider") : x.Provider, x.Forecast, Cat: c)))
            .GroupBy(x => x.Name).Select(g => (g.Key, g.Sum(x => x.Forecast), g.Any(x => x.Cat == CostCategory.Ai))).OrderByDescending(x => x.Item2).ToList();
        if (prov.Count > 0)
            wrap.Children.Add(Card(Loc.T("prj.dash.byProvider"), ChartControl.Bars(prov.Select((x, i) => (x.Key, x.Item2, (IBrush)Br(x.Item3 ? "#7C3AED" : "#0E7490"))).ToList(), M, false), 560));
        _host.Children.Add(wrap);
    }
}
