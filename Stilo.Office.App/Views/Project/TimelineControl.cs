using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Geometria condivisa tra righello e diagramma: da che giorno parte la scala e quanto è larga la giornata.</summary>
public sealed class TimeScale
{
    public DateTime Origin { get; set; } = DateTime.Today;
    public double DayW { get; set; } = 24;
    public int Days { get; set; } = 90;
    public double Width => Days * DayW;
    public double X(DateTime d) => (d.Date - Origin.Date).TotalDays * DayW;
}

/// <summary>Diagramma di Gantt: barre con avanzamento, riassuntive, traguardi, dipendenze, linea di oggi e percorso critico.</summary>
public sealed class TimelineControl : Control
{
    public ProjectPlan? Plan { get; set; }
    public IReadOnlyList<ProjectTask> Rows { get; set; } = Array.Empty<ProjectTask>();
    public TimeScale Scale { get; set; } = new();
    public int SelectedId { get; set; }
    public bool ShowCritical { get; set; }
    /// <summary>Baseline drawn under each bar (−1 = none).</summary>
    public int ShowBaseline { get; set; } = -1;

    public event Action<ProjectTask>? RowSelected, RowOpened;

    protected override Size MeasureOverride(Size availableSize) => new(Scale.Width, Rows.Count * TaskGridControl.RowH + 1);

    private double RowY(int i) => i * TaskGridControl.RowH;

    public override void Render(DrawingContext dc)
    {
        var h = Rows.Count * TaskGridControl.RowH + 1;
        var w = Scale.Width;
        var rh = TaskGridControl.RowH;
        dc.DrawRectangle(PUi.Bg, null, new Rect(0, 0, w, h));
        if (Plan == null) return;

        // giorni non lavorativi e linee verticali
        for (var d = 0; d < Scale.Days; d++)
        {
            var date = Scale.Origin.AddDays(d);
            var x = d * Scale.DayW;
            if (!Plan.Calendar.IsWorking(date)) dc.DrawRectangle(PUi.Weekend, null, new Rect(x, 0, Scale.DayW, h));
            if (date.DayOfWeek == DayOfWeek.Monday || Scale.DayW >= 30)
                dc.DrawLine(new Pen(date.DayOfWeek == DayOfWeek.Monday ? PUi.Line : PUi.LineSoft, 1), new Point(x, 0), new Point(x, h));
        }

        // righe: selezione e linee
        for (var i = 0; i < Rows.Count; i++)
        {
            if (Rows[i].Id == SelectedId) dc.DrawRectangle(PUi.Select, null, new Rect(0, RowY(i), w, rh));
            dc.DrawLine(new Pen(PUi.Line, 1), new Point(0, RowY(i) + rh), new Point(w, RowY(i) + rh));
        }

        // oggi
        var tx = Scale.X(DateTime.Today) + Scale.DayW / 2;
        if (tx >= 0 && tx <= w)
        {
            dc.DrawLine(new Pen(PUi.Today, 1.6), new Point(tx, 0), new Point(tx, h));
        }

        var index = new Dictionary<int, int>();
        for (var i = 0; i < Rows.Count; i++) index[Rows[i].Id] = i;

        // dipendenze sotto le barre
        for (var i = 0; i < Rows.Count; i++)
            foreach (var dep in Rows[i].Predecessors)
                if (index.TryGetValue(dep.TaskId, out var pi)) DrawLink(dc, Rows[pi], pi, Rows[i], i, dep.Type);

        // barre
        for (var i = 0; i < Rows.Count; i++) DrawBar(dc, Rows[i], i);
    }

    private (double x0, double x1) Span(ProjectTask t)
    {
        var x0 = Scale.X(t.Start);
        var x1 = t.IsMilestone ? x0 : Scale.X(t.Finish) + Scale.DayW;
        return (x0, x1);
    }

    private void DrawBar(DrawingContext dc, ProjectTask t, int row)
    {
        var rh = TaskGridControl.RowH;
        var cy = RowY(row) + rh / 2;
        var (x0, x1) = Span(t);
        if (ShowBaseline >= 0 && Baselines.Of(t, ShowBaseline) is { } bl && !t.IsSummary)
        {
            var bx0 = Scale.X(bl.Start); var bx1 = Scale.X(bl.Finish.AddDays(1));
            dc.DrawRectangle(PUi.Br("#94A3B8", 0.55), null, new Rect(bx0, cy + 7, Math.Max(4, bx1 - bx0), 5), 2, 2);
        }
        var crit = ShowCritical && t.IsCritical;
        var main = crit ? PUi.Crit : PUi.Bar;
        var soft = crit ? PUi.CritSoft : PUi.BarSoft;

        if (t.IsMilestone)
        {
            dc.DrawGeometry(main, null, new PolylineGeometry([new(x0, cy - 9), new(x0 + 9, cy), new(x0, cy + 9), new(x0 - 9, cy)], true));
            Label(dc, t, x0 + 14, cy);
            return;
        }
        if (t.IsSummary)
        {
            // short summaries (a day or two) get proportionally smaller ends, otherwise they merge into a black blob
            var w = Math.Max(14, x1 - x0); var tri = Math.Clamp(w / 5, 3, 7);
            var thick = w < 48 ? 3.0 : 6.0;                      // slim bar when short, so the two ends stay readable
            var top = cy - 4;
            dc.DrawRectangle(PUi.Ink, null, new Rect(x0, top, w, thick), 1, 1);
            dc.DrawGeometry(PUi.Ink, null, new PolylineGeometry([new(x0, top), new(x0 + tri, top), new(x0, top + tri + thick)], true));
            dc.DrawGeometry(PUi.Ink, null, new PolylineGeometry([new(x0 + w, top), new(x0 + w - tri, top), new(x0 + w, top + tri + thick)], true));
            if (t.PercentComplete > 0) dc.DrawRectangle(PUi.Accent, null, new Rect(x0, top, w * Math.Min(100, t.PercentComplete) / 100, thick), 1, 1);
            Label(dc, t, x0 + w + 10, cy);
            return;
        }
        var r = new Rect(x0, cy - 10, Math.Max(6, x1 - x0), 20);
        dc.DrawRectangle(soft, new Pen(main, 1.2), r, 4, 4);
        if (t.PercentComplete > 0)
        {
            var done = new Rect(r.X, r.Y, r.Width * Math.Min(100, t.PercentComplete) / 100, r.Height);
            using (dc.PushClip(new RoundedRect(r, 4))) dc.DrawRectangle(main, null, done);
        }
        // split task: the work pauses on these days, the bar is cut and a dotted line shows it goes on afterwards
        foreach (var pd in t.PausedDates)
        {
            var px = Scale.X(pd); var pw = Scale.DayW;
            if (px < r.X - 1 || px + pw > r.Right + 1) continue;
            dc.DrawRectangle(PUi.Bg, null, new Rect(px, r.Y - 1, pw, r.Height + 2));
            dc.DrawLine(new Pen(main, 1.2, new DashStyle([2, 2], 0)), new Point(px, cy), new Point(px + pw, cy));
        }
        Label(dc, t, r.Right + 10, cy);
    }

    private static void Label(DrawingContext dc, ProjectTask t, double x, double cy)
    {
        var s = PUi.Text(t.Name, 11.5, PUi.Muted);
        dc.DrawText(s, new Point(x, cy - s.Height / 2));
    }

    private void DrawLink(DrawingContext dc, ProjectTask pred, int pi, ProjectTask succ, int si, DependencyType type)
    {
        var rh = TaskGridControl.RowH;
        var yp = RowY(pi) + rh / 2;
        var ys = RowY(si) + rh / 2;
        var (ps, pe) = Span(pred);
        var (ss, se) = Span(succ);
        var pen = new Pen(Brush(pred, succ), 1.3, lineJoin: PenLineJoin.Round);
        var pts = new List<Point>();
        double ax, ay = ys; var dir = 1;
        switch (type)
        {
            case DependencyType.StartToStart:
                pts.Add(new(ps, yp)); pts.Add(new(Math.Min(ps, ss) - 9, yp)); pts.Add(new(Math.Min(ps, ss) - 9, ys)); pts.Add(new(ss, ys)); ax = ss; break;
            case DependencyType.FinishToFinish:
                { var x = Math.Max(pe, se) + 9; pts.Add(new(pe, yp)); pts.Add(new(x, yp)); pts.Add(new(x, ys)); pts.Add(new(se, ys)); ax = se; dir = -1; break; }
            case DependencyType.StartToFinish:
                { var x = Math.Min(ps, se) - 9; pts.Add(new(ps, yp)); pts.Add(new(x, yp)); pts.Add(new(x, ys)); pts.Add(new(se, ys)); ax = se; dir = -1; break; }
            default:
                if (ss >= pe + 18) { pts.Add(new(pe, yp)); pts.Add(new(pe + 9, yp)); pts.Add(new(pe + 9, ys)); pts.Add(new(ss, ys)); }
                else
                {
                    var ym = yp + (ys > yp ? rh / 2 : -rh / 2);
                    pts.Add(new(pe, yp)); pts.Add(new(pe + 9, yp)); pts.Add(new(pe + 9, ym)); pts.Add(new(ss - 9, ym)); pts.Add(new(ss - 9, ys)); pts.Add(new(ss, ys));
                }
                ax = ss; break;
        }
        for (var i = 0; i + 1 < pts.Count; i++) dc.DrawLine(pen, pts[i], pts[i + 1]);
        dc.DrawGeometry(pen.Brush, null, new PolylineGeometry([new(ax, ay), new(ax - 6 * dir, ay - 3.5), new(ax - 6 * dir, ay + 3.5)], true));
    }

    private IBrush Brush(ProjectTask pred, ProjectTask succ) => ShowCritical && pred.IsCritical && succ.IsCritical ? PUi.Crit : PUi.Faint;

    private int RowAtY(double y) => (int)(y / TaskGridControl.RowH);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;
        var row = RowAtY(pt.Position.Y);
        if (row < 0 || row >= Rows.Count) return;
        RowSelected?.Invoke(Rows[row]);
        if (e.ClickCount == 2) RowOpened?.Invoke(Rows[row]);
    }
}

/// <summary>Righello del tempo: mesi in alto, giorni (o inizio settimana) in basso. Si sposta con lo scorrimento orizzontale.</summary>
public sealed class RulerControl : Control
{
    public const double H = 48;
    public TimeScale Scale { get; set; } = new();

    protected override Size MeasureOverride(Size availableSize) => new(Scale.Width, H);

    public override void Render(DrawingContext dc)
    {
        var w = Scale.Width;
        dc.DrawRectangle(PUi.HeaderBg, null, new Rect(0, 0, w, H));
        dc.DrawLine(new Pen(PUi.Line, 1), new Point(0, H - 0.5), new Point(w, H - 0.5));
        var culture = PUi.Culture;
        DateTime? monthStart = null;
        double monthX = 0;
        for (var d = 0; d <= Scale.Days; d++)
        {
            var date = Scale.Origin.AddDays(d);
            var x = d * Scale.DayW;
            if (monthStart == null) { monthStart = date; monthX = x; }
            if (date.Day == 1 || d == Scale.Days)
            {
                if (date.Day == 1 && d > 0 || d == Scale.Days)
                {
                    var label = PUi.Text(monthStart.Value.ToString("MMMM yyyy", culture), 12, PUi.Ink, FontWeight.SemiBold, x - monthX - 8);
                    dc.DrawText(label, new Point(monthX + 8, 6));
                    dc.DrawLine(new Pen(PUi.Line, 1), new Point(x, 0), new Point(x, H / 2));
                    monthStart = date; monthX = x;
                }
            }
            if (d == Scale.Days) break;
            if (Scale.DayW >= 22)
            {
                var t = PUi.Text(date.Day.ToString(), 10.5, date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? PUi.Faint : PUi.Muted);
                dc.DrawText(t, new Point(x + (Scale.DayW - t.Width) / 2, H / 2 + 6));
            }
            else if (date.DayOfWeek == DayOfWeek.Monday)
            {
                var t = PUi.Text(date.ToString("d MMM", culture), 10.5, PUi.Muted, FontWeight.Normal, Scale.DayW * 7 - 4);
                dc.DrawText(t, new Point(x + 3, H / 2 + 6));
            }
            if (date.DayOfWeek == DayOfWeek.Monday) dc.DrawLine(new Pen(PUi.LineSoft, 1), new Point(x, H / 2), new Point(x, H));
        }
        var tx = Scale.X(DateTime.Today) + Scale.DayW / 2;
        if (tx >= 0 && tx <= w) dc.DrawEllipse(PUi.Today, null, new Point(tx, H - 5), 4, 4);
    }
}
