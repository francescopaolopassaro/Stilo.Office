using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Diagramma di rete (PERT): un riquadro per attività, in colonne per profondità di dipendenza, con frecce fra predecessori e successori e il percorso critico in rosso.</summary>
public sealed class NetworkControl : Control
{
    private const double BoxW = 190, BoxH = 58, GapX = 70, GapY = 22, Pad = 24;
    public ProjectPlan? Plan { get; set; }
    public IReadOnlyList<ProjectTask> Tasks { get; set; } = Array.Empty<ProjectTask>();
    public int SelectedId { get; set; }

    private readonly Dictionary<int, Rect> _boxes = new();

    private void Layout()
    {
        _boxes.Clear();
        if (Plan == null) return;
        var leaves = Tasks.Where(t => !t.IsSummary).ToList();
        var ids = leaves.Select(t => t.Id).ToHashSet();
        var layer = new Dictionary<int, int>();
        int Layer(ProjectTask t, HashSet<int> guard)
        {
            if (layer.TryGetValue(t.Id, out var l)) return l;
            if (!guard.Add(t.Id)) return 0;
            var v = 0;
            foreach (var d in t.Predecessors) if (ids.Contains(d.TaskId) && Plan.Find(d.TaskId) is { } p) v = Math.Max(v, Layer(p, guard) + 1);
            return layer[t.Id] = v;
        }
        foreach (var t in leaves) Layer(t, new HashSet<int>());
        foreach (var g in leaves.GroupBy(t => layer[t.Id]))
        {
            var y = Pad;
            foreach (var t in g.OrderBy(t => t.Es()))
            {
                _boxes[t.Id] = new Rect(Pad + g.Key * (BoxW + GapX), y, BoxW, BoxH);
                y += BoxH + GapY;
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Layout();
        return _boxes.Count == 0 ? new Size(200, 100) : new Size(_boxes.Values.Max(r => r.Right) + Pad, _boxes.Values.Max(r => r.Bottom) + Pad);
    }

    public override void Render(DrawingContext dc)
    {
        dc.DrawRectangle(PUi.Bg, null, new Rect(Bounds.Size));
        Layout();
        if (Plan == null) return;
        foreach (var t in Tasks.Where(t => !t.IsSummary))
            foreach (var d in t.Predecessors)
            {
                if (!_boxes.TryGetValue(d.TaskId, out var a) || !_boxes.TryGetValue(t.Id, out var b)) continue;
                var crit = t.IsCritical && (Plan.Find(d.TaskId)?.IsCritical ?? false);
                var p0 = new Point(a.Right, a.Center.Y); var p1 = new Point(b.X, b.Center.Y);
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(p0, false); c.CubicBezierTo(new Point(p0.X + 34, p0.Y), new Point(p1.X - 34, p1.Y), p1); c.EndFigure(false); }
                dc.DrawGeometry(null, new Pen(crit ? PUi.Crit : PUi.Br("#94A3B8"), crit ? 1.8 : 1.2), g);
                dc.DrawGeometry(crit ? PUi.Crit : PUi.Br("#94A3B8"), null, new PolylineGeometry([new(p1.X, p1.Y), new(p1.X - 7, p1.Y - 4), new(p1.X - 7, p1.Y + 4)], true));
            }
        foreach (var t in Tasks.Where(t => !t.IsSummary))
        {
            if (!_boxes.TryGetValue(t.Id, out var r)) continue;
            var crit = t.IsCritical;
            dc.DrawRectangle(t.Id == SelectedId ? PUi.Select : Brushes.White, new Pen(crit ? PUi.Crit : PUi.Line, crit ? 1.8 : 1), r, 8, 8);
            var title = PUi.Text(t.Wbs + "  " + t.Name, 12.5, PUi.Ink); title.MaxTextWidth = BoxW - 16; title.MaxTextHeight = 18;
            dc.DrawText(title, new Point(r.X + 8, r.Y + 6));
            var sub = PUi.Text($"{PUi.Date(t.Start)} → {PUi.Date(t.Finish)}", 11, PUi.Muted); sub.MaxTextWidth = BoxW - 16;
            dc.DrawText(sub, new Point(r.X + 8, r.Y + 25));
            var bar = new Rect(r.X + 8, r.Bottom - 12, BoxW - 16, 5);
            dc.DrawRectangle(PUi.Br("#E5EAE5"), null, bar, 2, 2);
            if (t.PercentComplete > 0) dc.DrawRectangle(crit ? PUi.Crit : PUi.Accent, null, new Rect(bar.X, bar.Y, bar.Width * Math.Min(100, t.PercentComplete) / 100, 5), 2, 2);
        }
        if (_boxes.Count == 0) dc.DrawText(PUi.Text(Loc.T("prj.net.none"), 13, PUi.Muted), new Point(Pad, Pad));
    }
}

internal static class NetworkExt
{
    public static double Es(this ProjectTask t) => (t.Start - DateTime.MinValue).TotalDays;
}
