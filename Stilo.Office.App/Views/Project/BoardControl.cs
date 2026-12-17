using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;
using ProjectStatus = Stilo.Office.Project.TaskStatus;

namespace Stilo.Office.App.Views.Project;

/// <summary>Board kanban: tre colonne (da fare, in corso, completate); una scheda si trascina da una colonna all'altra.</summary>
public sealed class BoardControl : Control
{
    private const double Gap = 16, Pad = 18, HeaderH = 44, CardH = 104, CardGap = 10;
    private static readonly ProjectStatus[] Columns = [ProjectStatus.NotStarted, ProjectStatus.InProgress, ProjectStatus.Done];
    private static readonly string[] Keys = ["prj.board.todo", "prj.board.doing", "prj.board.done"];

    public ProjectPlan? Plan { get; set; }
    public int SelectedId { get; set; }

    public event Action<ProjectTask>? CardSelected, CardOpened;
    public event Action<ProjectTask, ProjectStatus>? CardMoved;

    private ProjectTask? _drag;
    private Point _dragAt, _dragStart;
    private bool _moved;

    /// <summary>Tasks allowed by the active view (null = all).</summary>
    public Func<ProjectTask, bool>? Allow { get; set; }

    private IEnumerable<ProjectTask> Cards(ProjectStatus s) => Plan == null ? [] : Plan.Tasks.Where(t => !t.IsSummary && ProjectPlan.StatusOf(t) == s && (Allow == null || Allow(t)));

    private double ColW(double total) => Math.Max(230, (total - 2 * Pad - 2 * Gap) / 3);
    private double ColX(int i, double total) => Pad + i * (ColW(total) + Gap);

    protected override Size MeasureOverride(Size availableSize)
    {
        var w = double.IsInfinity(availableSize.Width) ? 900 : availableSize.Width;
        var most = Columns.Max(s => Cards(s).Count());
        return new Size(Math.Max(w, 3 * 230 + 2 * Gap + 2 * Pad), HeaderH + 24 + most * (CardH + CardGap) + 120);
    }

    public override void Render(DrawingContext dc)
    {
        var total = Bounds.Width;
        var h = Bounds.Height;
        dc.DrawRectangle(PUi.HeaderBg, null, new Rect(0, 0, total, h));
        if (Plan == null) return;
        for (var i = 0; i < Columns.Length; i++)
        {
            var x = ColX(i, total);
            var w = ColW(total);
            var cards = Cards(Columns[i]).ToList();
            dc.DrawRectangle(PUi.Bg, new Pen(PUi.Line, 1), new Rect(x, 14, w, h - 28), 8, 8);
            var accent = Columns[i] switch { ProjectStatus.Done => PUi.Accent, ProjectStatus.InProgress => PUi.Bar, _ => PUi.Faint };
            dc.DrawRectangle(accent, null, new Rect(x + 14, 14 + 17, 4, 18), 2, 2);
            var title = PUi.Text(Loc.T(Keys[i]), 14, PUi.Ink, FontWeight.SemiBold, w - 80);
            dc.DrawText(title, new Point(x + 26, 14 + 26 - title.Height / 2));
            var count = PUi.Text(cards.Count.ToString(), 12, PUi.Muted, FontWeight.SemiBold);
            dc.DrawRectangle(PUi.Chip, null, new Rect(x + w - 14 - count.Width - 14, 14 + 14, count.Width + 14, 24), 12, 12);
            dc.DrawText(count, new Point(x + w - 14 - count.Width - 7, 14 + 26 - count.Height / 2));
            for (var k = 0; k < cards.Count; k++)
            {
                if (cards[k] == _drag && _moved) continue;
                DrawCard(dc, cards[k], new Rect(x + 12, 14 + HeaderH + k * (CardH + CardGap), w - 24, CardH), false);
            }
        }
        if (_drag != null && _moved)
        {
            var w = ColW(total) - 24;
            DrawCard(dc, _drag, new Rect(_dragAt.X - w / 2, _dragAt.Y - 20, w, CardH), true);
        }
    }

    private void DrawCard(DrawingContext dc, ProjectTask t, Rect r, bool ghost)
    {
        if (ghost) dc.DrawRectangle(PUi.Br("#000000", 0.10), null, new Rect(r.X + 3, r.Y + 5, r.Width, r.Height), 8, 8);
        var selected = t.Id == SelectedId;
        dc.DrawRectangle(PUi.White, new Pen(selected ? PUi.Accent : PUi.Line, selected ? 2 : 1), r, 8, 8);
        var late = !t.IsComplete && t.Finish < DateTime.Today;
        if (t.IsCritical) dc.DrawRectangle(PUi.Crit, null, new Rect(r.X, r.Y + 10, 3, r.Height - 20), 1.5, 1.5);

        var x = r.X + 14; var maxW = r.Width - 28;
        var name = PUi.Text(t.Name, 13.5, PUi.Ink, FontWeight.SemiBold, maxW);
        dc.DrawText(name, new Point(x, r.Y + 12));
        var parent = t.ParentId is { } pid ? Plan?.Find(pid)?.Name : null;
        if (parent != null)
        {
            var ph = PUi.Text(parent, 11, PUi.Muted, FontWeight.Normal, maxW);
            dc.DrawText(ph, new Point(x, r.Y + 33));
        }
        var date = PUi.Text(t.IsMilestone ? PUi.Date(t.Start) : PUi.Date(t.Start) + " – " + PUi.Date(t.Finish), 11.5, late ? PUi.Crit : PUi.Muted, late ? FontWeight.SemiBold : FontWeight.Normal, maxW);
        dc.DrawText(date, new Point(x, r.Y + 54));

        // avanzamento
        if (!t.IsMilestone)
        {
            var bar = new Rect(x, r.Y + r.Height - 14, maxW - 70, 5);
            dc.DrawRectangle(PUi.Chip, null, bar, 2.5, 2.5);
            if (t.PercentComplete > 0) dc.DrawRectangle(PUi.Accent, null, new Rect(bar.X, bar.Y, bar.Width * Math.Min(100, t.PercentComplete) / 100, bar.Height), 2.5, 2.5);
        }
        else
        {
            var d = new Point(x + 6, r.Y + r.Height - 12);
            dc.DrawGeometry(PUi.Bar, null, new PolylineGeometry([new(d.X, d.Y - 6), new(d.X + 6, d.Y), new(d.X, d.Y + 6), new(d.X - 6, d.Y)], true));
        }

        // assegnati
        if (Plan != null)
        {
            var ax = r.Right - 14;
            foreach (var a in t.Assignments.Take(3).Reverse())
            {
                var res = Plan.Resources.FirstOrDefault(q => q.Id == a.ResourceId);
                if (res == null) continue;
                PUi.DrawAvatar(dc, ax - 10, r.Y + r.Height - 20, 10, PUi.Avatar(res.Id), res.Initials);
                ax -= 21;
            }
        }
    }

    private int? ColumnAt(double x)
    {
        for (var i = 0; i < Columns.Length; i++)
        {
            var cx = ColX(i, Bounds.Width);
            if (x >= cx - Gap / 2 && x <= cx + ColW(Bounds.Width) + Gap / 2) return i;
        }
        return null;
    }

    private ProjectTask? CardAt(Point p)
    {
        var col = ColumnAt(p.X);
        if (col == null) return null;
        var idx = (int)((p.Y - 14 - HeaderH) / (CardH + CardGap));
        if (p.Y < 14 + HeaderH || idx < 0) return null;
        var cards = Cards(Columns[col.Value]).ToList();
        if (idx >= cards.Count) return null;
        var within = (p.Y - 14 - HeaderH) - idx * (CardH + CardGap);
        return within <= CardH ? cards[idx] : null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;
        var card = CardAt(pt.Position);
        if (card == null) return;
        CardSelected?.Invoke(card);
        if (e.ClickCount == 2) { CardOpened?.Invoke(card); return; }
        _drag = card; _dragStart = _dragAt = pt.Position; _moved = false;
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag == null) return;
        _dragAt = e.GetPosition(this);
        if (!_moved && (Math.Abs(_dragAt.X - _dragStart.X) > 5 || Math.Abs(_dragAt.Y - _dragStart.Y) > 5)) _moved = true;
        if (_moved) InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag == null) return;
        var card = _drag; var moved = _moved;
        _drag = null; _moved = false;
        e.Pointer.Capture(null);
        if (moved && ColumnAt(e.GetPosition(this).X) is { } col && Columns[col] != ProjectPlan.StatusOf(card)) CardMoved?.Invoke(card, Columns[col]);
        InvalidateVisual();
    }
}
