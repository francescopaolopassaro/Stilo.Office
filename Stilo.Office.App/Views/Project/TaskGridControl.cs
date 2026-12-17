using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Tabella delle attività: numero, completamento, nome con struttura, assegnatari, durata, dipendenze, inizio e fine.</summary>
public sealed class TaskGridControl : Control
{
    public const double RowH = 34;
    // numero, spunta, nome, assegnati, durata, dipende da, inizio, fine
    public static readonly double[] Cols = [42, 34, 280, 120, 84, 112, 104, 104];
    public static double TotalWidth => Cols.Sum();

    public ProjectPlan? Plan { get; set; }
    public IReadOnlyList<ProjectTask> Rows { get; set; } = Array.Empty<ProjectTask>();
    public int SelectedId { get; set; }

    public event Action<ProjectTask>? RowSelected, ToggleDone, ToggleCollapse, RowOpened;

    protected override Size MeasureOverride(Size availableSize) => new(TotalWidth, Rows.Count * RowH + 1);

    public static double ColX(int col) => Cols.Take(col).Sum();

    public override void Render(DrawingContext dc)
    {
        var w = TotalWidth;
        dc.DrawRectangle(PUi.Bg, null, new Rect(0, 0, w, Rows.Count * RowH + 1));
        var today = DateTime.Today;
        for (var i = 0; i < Rows.Count; i++)
        {
            var t = Rows[i];
            var y = i * RowH;
            if (t.Id == SelectedId) dc.DrawRectangle(PUi.Select, null, new Rect(0, y, w, RowH));
            dc.DrawLine(new Pen(PUi.Line, 1), new Point(0, y + RowH), new Point(w, y + RowH));
            var cy = y + RowH / 2;
            var summary = t.IsSummary;
            var weight = summary ? FontWeight.Bold : FontWeight.Normal;
            var ink = t.IsComplete && !summary ? PUi.Muted : PUi.Ink;

            // numero
            var num = PUi.Text(t.Id.ToString(), 11, PUi.Faint);
            dc.DrawText(num, new Point(ColX(0) + Cols[0] - 8 - num.Width, cy - num.Height / 2));

            // cerchio di completamento
            var cx = ColX(1) + Cols[1] / 2;
            if (t.IsComplete)
            {
                dc.DrawEllipse(PUi.Accent, null, new Point(cx, cy), 8, 8);
                dc.DrawLine(new Pen(PUi.White, 1.8, lineCap: PenLineCap.Round), new Point(cx - 3.6, cy + 0.2), new Point(cx - 1, cy + 2.8));
                dc.DrawLine(new Pen(PUi.White, 1.8, lineCap: PenLineCap.Round), new Point(cx - 1, cy + 2.8), new Point(cx + 3.8, cy - 2.6));
            }
            else
            {
                dc.DrawEllipse(null, new Pen(PUi.Faint, 1.4), new Point(cx, cy), 7.5, 7.5);
                if (t.PercentComplete > 0 && !summary)
                    dc.DrawEllipse(PUi.Accent, null, new Point(cx, cy), 3, 3);
            }

            // nome con rientro e freccia
            var indent = (t.OutlineLevel - 1) * 20;
            var nx = ColX(2) + 8 + indent;
            if (summary)
            {
                var ax = nx + 6; var pen = new Pen(PUi.Ink, 1.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
                if (t.IsCollapsed) { dc.DrawLine(pen, new Point(ax - 2, cy - 4), new Point(ax + 2.5, cy)); dc.DrawLine(pen, new Point(ax + 2.5, cy), new Point(ax - 2, cy + 4)); }
                else { dc.DrawLine(pen, new Point(ax - 4, cy - 2), new Point(ax, cy + 2.5)); dc.DrawLine(pen, new Point(ax, cy + 2.5), new Point(ax + 4, cy - 2)); }
                nx += 16;
            }
            else if (t.IsMilestone)
            {
                var d = new Point(nx + 6, cy);
                dc.DrawGeometry(PUi.Bar, null, new PolylineGeometry([new(d.X, d.Y - 5), new(d.X + 5, d.Y), new(d.X, d.Y + 5), new(d.X - 5, d.Y)], true));
                nx += 16;
            }
            var avail = ColX(2) + Cols[2] - nx - 6;
            var name = PUi.Text(t.Name, 13, ink, weight, avail);
            dc.DrawText(name, new Point(nx, cy - name.Height / 2));
            if (t.IsComplete && !summary)
                dc.DrawLine(new Pen(PUi.Muted, 1), new Point(nx, cy), new Point(nx + Math.Min(name.Width, avail), cy));

            // assegnati
            if (Plan != null && t.Assignments.Count > 0)
            {
                var ax = ColX(3) + 8;
                var shown = Math.Min(3, t.Assignments.Count);
                for (var k = 0; k < shown; k++)
                {
                    var res = Plan.Resources.FirstOrDefault(r => r.Id == t.Assignments[k].ResourceId);
                    if (res == null) continue;
                    PUi.DrawAvatar(dc, ax + 11, cy, 11, PUi.Avatar(res.Id), res.Initials);
                    ax += 25;
                }
                if (t.Assignments.Count > shown)
                {
                    var more = PUi.Text("+" + (t.Assignments.Count - shown), 10.5, PUi.Muted, FontWeight.SemiBold);
                    dc.DrawRectangle(PUi.Chip, null, new Rect(ax + 1, cy - 10, more.Width + 10, 20), 4, 4);
                    dc.DrawText(more, new Point(ax + 6, cy - more.Height / 2));
                }
            }

            // durata
            var dur = PUi.Text(PUi.Days(t.SpanDays), 12.5, ink, summary ? FontWeight.Bold : FontWeight.Normal);
            dc.DrawText(dur, new Point(ColX(4) + Cols[4] - 10 - dur.Width, cy - dur.Height / 2));

            // dipende da
            var dx = ColX(5) + 8;
            foreach (var p in t.Predecessors.Take(3))
            {
                var chip = PUi.Text(p.TaskId.ToString(), 11, PUi.Muted, FontWeight.SemiBold);
                dc.DrawRectangle(PUi.Chip, null, new Rect(dx, cy - 10, chip.Width + 14, 20), 4, 4);
                dc.DrawText(chip, new Point(dx + 7, cy - chip.Height / 2));
                dx += chip.Width + 20;
            }

            // inizio e fine, con evidenza dei ritardi
            var st = PUi.Text(PUi.Date(t.Start), 12.5, ink, summary ? FontWeight.Bold : FontWeight.Normal);
            dc.DrawText(st, new Point(ColX(6) + 8, cy - st.Height / 2));
            var fin = PUi.Text(PUi.Date(t.Finish), 12.5, ink, summary ? FontWeight.Bold : FontWeight.Normal);
            var late = !t.IsComplete && t.Finish < today;
            if (late) dc.DrawRectangle(PUi.Late, null, new Rect(ColX(7) + 4, cy - 11, Cols[7] - 8, 22), 11, 11);
            dc.DrawText(fin, new Point(ColX(7) + 10, cy - fin.Height / 2));
        }
    }

    private (int row, int col, double xIn) Hit(Point p)
    {
        var row = (int)(p.Y / RowH);
        var x = p.X;
        for (var c = 0; c < Cols.Length; c++) { if (x < Cols[c]) return (row, c, x); x -= Cols[c]; }
        return (row, Cols.Length - 1, x);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;
        var (row, col, _) = Hit(pt.Position);
        if (row < 0 || row >= Rows.Count) return;
        var t = Rows[row];
        if (col == 1) { ToggleDone?.Invoke(t); return; }
        if (col == 2 && t.IsSummary)
        {
            var ax = ColX(2) + 8 + (t.OutlineLevel - 1) * 20;
            if (pt.Position.X >= ax - 2 && pt.Position.X <= ax + 16) { ToggleCollapse?.Invoke(t); return; }
        }
        RowSelected?.Invoke(t);
        if (e.ClickCount == 2) RowOpened?.Invoke(t);
    }
}

/// <summary>Intestazione delle colonne della tabella (resta ferma mentre le righe scorrono).</summary>
public sealed class GridHeaderControl : Control
{
    public const double Height0 = 48;
    private static readonly string[] Keys = ["prj.col.id", "", "prj.col.name", "prj.col.assigned", "prj.col.duration", "prj.col.depends", "prj.col.start", "prj.col.finish"];

    protected override Size MeasureOverride(Size availableSize) => new(TaskGridControl.TotalWidth, Height0);

    public override void Render(DrawingContext dc)
    {
        dc.DrawRectangle(PUi.HeaderBg, null, new Rect(0, 0, TaskGridControl.TotalWidth, Height0));
        dc.DrawLine(new Pen(PUi.Line, 1), new Point(0, Height0 - 0.5), new Point(TaskGridControl.TotalWidth, Height0 - 0.5));
        for (var c = 0; c < Keys.Length; c++)
        {
            if (Keys[c].Length == 0) continue;
            var t = PUi.Text(Loc.T(Keys[c]), 12, PUi.Muted, FontWeight.SemiBold, TaskGridControl.Cols[c] - 10);
            var x = TaskGridControl.ColX(c) + (c == 0 ? TaskGridControl.Cols[0] - 8 - t.Width : c == 4 ? TaskGridControl.Cols[4] - 10 - t.Width : 8);
            dc.DrawText(t, new Point(x, Height0 / 2 - t.Height / 2));
        }
    }
}
