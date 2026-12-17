using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Core.Calendar;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>Intestazione di Giorno/Settimana: nome e numero del giorno (oggi evidenziato) e fascia «tutto il giorno».</summary>
public sealed class DayHeaderControl : Control
{
    private const double Top = 64, RowH = 22, MaxRows = 4;

    private sealed class Chip { public CalItem Item = null!; public int C1, C2, Row; public Rect Rect; }

    private IReadOnlyList<DateTime> _days = [];
    private CalendarSettings _s = new();
    private List<Chip> _chips = [];
    private int _rows;

    public Action<Guid, DateTime, bool>? TaskDropped;
    private int _dropCol = -1;

    public DayHeaderControl()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            var p = e.GetPosition(this);
            var ok = CalDrag.TaskId is not null && _days.Count > 0 && p.X >= TimeGridControl.Gutter;
            e.DragEffects = ok ? DragDropEffects.Move : DragDropEffects.None;
            _dropCol = ok ? Math.Clamp((int)((p.X - TimeGridControl.Gutter) / ColW), 0, _days.Count - 1) : -1;
            InvalidateVisual(); e.Handled = true;
        });
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => { _dropCol = -1; InvalidateVisual(); });
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            var c = _dropCol; _dropCol = -1; InvalidateVisual();
            if (CalDrag.TaskId is { } id && c >= 0) TaskDropped?.Invoke(id, _days[c].Date, false);
            e.Handled = true;
        });
    }

    public Action<CalItem>? ItemActivated;
    public Action<DateTime>? DayClicked;
    public Action<DateTime>? CreateAllDay;

    public void Update(IReadOnlyList<DateTime> days, List<CalItem> items, CalendarSettings s)
    {
        _days = days; _s = s; _chips = [];
        var ordered = items.Where(i => i.Banner).OrderBy(i => i.Start).ThenByDescending(i => i.End - i.Start).ToList();
        var rowEnds = new List<int>();
        foreach (var it in ordered)
        {
            var c1 = days.ToList().FindIndex(d => d.Date >= it.Start.Date);
            var lastDay = it.LastDay;
            var c2 = days.ToList().FindLastIndex(d => d.Date <= lastDay);
            if (c1 < 0 && it.Start.Date < days[0].Date) c1 = 0;
            if (c1 < 0 || c2 < c1) continue;
            var row = rowEnds.FindIndex(e => e < c1);
            if (row < 0) { rowEnds.Add(c2); row = rowEnds.Count - 1; } else rowEnds[row] = c2;
            _chips.Add(new Chip { Item = it, C1 = c1, C2 = c2, Row = row });
        }
        _rows = (int)Math.Min(MaxRows, Math.Max(rowEnds.Count, 0));
        Height = Top + (_rows == 0 ? 8 : _rows * RowH + 8);
        InvalidateVisual();
    }

    private double ColW => _days.Count == 0 ? 1 : Math.Max(1, (Bounds.Width - TimeGridControl.Gutter) / _days.Count);

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width; var h = Bounds.Height; var colW = ColW; var g = TimeGridControl.Gutter;
        ctx.DrawRectangle(CalUi.Panel, null, new Rect(0, 0, w, h));
        var today = DateTime.Today;
        var line = new Pen(CalUi.Br("#E7DFCC"), 1);
        for (var d = 0; d < _days.Count; d++)
        {
            var x = g + d * colW; var day = _days[d]; var isToday = day.Date == today;
            if (isToday) ctx.DrawRectangle(CalUi.Today, null, new Rect(x, 0, colW, h));
            else if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) ctx.DrawRectangle(CalUi.Weekend, null, new Rect(x, 0, colW, h));
            ctx.DrawLine(line, new Point(Math.Round(x) + .5, 0), new Point(Math.Round(x) + .5, h));

            var name = CalUi.Text(CalUi.DayName(day).ToUpper(CalUi.Culture).TrimEnd('.'), 11, isToday ? CalUi.Accent : CalUi.Muted, FontWeight.SemiBold);
            var cx = x + colW / 2;
            ctx.DrawText(name, new Point(cx - name.Width / 2, 8));
            var num = CalUi.Text(day.Day.ToString(), 20, isToday ? CalUi.White : CalUi.Ink, FontWeight.SemiBold);
            if (isToday) ctx.DrawEllipse(CalUi.Accent, null, new Point(cx, 38), 18, 18);
            ctx.DrawText(num, new Point(cx - num.Width / 2, 38 - num.Height / 2));
        }
        if (_dropCol >= 0) ctx.DrawRectangle(CalUi.Br("#9C7434", .14), new Pen(CalUi.Accent, 2), new Rect(g + _dropCol * colW + 1, 1, colW - 2, h - 3), 8, 8);
        ctx.DrawLine(line, new Point(g - 6, h - .5), new Point(w, h - .5));

        if (_s.ShowWeekNumbers && _days.Count > 0)
        {
            var wk = CalUi.Text("W" + CalUi.WeekNumber(_days[Math.Min(3, _days.Count - 1)]), 10.5, CalUi.Faint, FontWeight.SemiBold);
            ctx.DrawText(wk, new Point(g - wk.Width - 12, 30));
        }

        foreach (var c in _chips.Where(c => c.Row < MaxRows)) { c.Rect = ChipRect(c); DrawChip(ctx, c); }
    }

    private Rect ChipRect(Chip c)
    {
        var colW = ColW;
        return new Rect(TimeGridControl.Gutter + c.C1 * colW + 3, Top + c.Row * RowH, (c.C2 - c.C1 + 1) * colW - 6, RowH - 3);
    }

    private void DrawChip(DrawingContext ctx, Chip c)
    {
        var it = c.Item; var r = c.Rect; var col = CalUi.ColorOf(it.Color, _s.DefaultColor); var solid = new SolidColorBrush(col);
        using (ctx.PushOpacity(it.IsTask && it.Done ? .55 : 1))
        {
            if (it.IsTask)
            {
                ctx.DrawRectangle(CalUi.White, new Pen(solid, 1.3), r, 6, 6);
                ctx.DrawEllipse(it.Done ? solid : null, new Pen(solid, 1.5), new Point(r.X + 11, r.Center.Y), 4.5, 4.5);
                var t = CalUi.Text(it.Title, 11.5, CalUi.Ink, FontWeight.SemiBold, r.Width - 28);
                ctx.DrawText(t, new Point(r.X + 22, r.Center.Y - t.Height / 2));
                if (it.Done) ctx.DrawLine(new Pen(CalUi.Ink, 1), new Point(r.X + 22, r.Center.Y), new Point(r.X + 22 + Math.Min(t.Width, r.Width - 28), r.Center.Y));
            }
            else
            {
                ctx.DrawRectangle(solid, null, r, 6, 6);
                ctx.DrawText(CalUi.Text(it.Title, 11.5, CalUi.White, FontWeight.SemiBold, r.Width - 14), new Point(r.X + 7, r.Y + 2.5));
            }
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var p = e.GetCurrentPoint(this);
        if (!p.Properties.IsLeftButtonPressed || _days.Count == 0) return;
        var pt = p.Position;
        var chip = _chips.LastOrDefault(c => c.Row < MaxRows && c.Rect.Contains(pt));
        if (chip is not null) { ItemActivated?.Invoke(chip.Item); return; }
        if (pt.X < TimeGridControl.Gutter) return;
        var day = _days[Math.Clamp((int)((pt.X - TimeGridControl.Gutter) / ColW), 0, _days.Count - 1)];
        if (pt.Y < Top - 4) { DayClicked?.Invoke(day); return; }
        if (e.ClickCount >= 2) CreateAllDay?.Invoke(day);
    }
}
