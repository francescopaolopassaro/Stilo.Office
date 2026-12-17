using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Core.Calendar;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>Vista Mese: settimane in righe, eventi su più giorni come barre continue, «+N» quando non c'è spazio.</summary>
public sealed class MonthGridControl : Control
{
    private const double HeaderH = 30, NumH = 28, RowH = 21, FooterH = 16;

    private sealed class Chip { public CalItem Item = null!; public int Week, C1, C2, Row; public Rect Rect; }

    private DateTime _month = DateTime.Today;
    private List<DateTime> _cells = [];
    private List<CalItem> _items = [];
    private CalendarSettings _s = new();
    private DayOfWeek _first;
    private int _cols = 7;
    private List<Chip> _chips = [];
    private CalItem? _drag;
    private Point _press;
    private bool _moved;
    private DateTime _hoverDay;

    public Action<Guid, DateTime, bool>? TaskDropped;
    private int _dropCell = -1;

    public MonthGridControl()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            var cell = CalDrag.TaskId is null ? -1 : CellAt(e.GetPosition(this));
            e.DragEffects = cell >= 0 ? DragDropEffects.Move : DragDropEffects.None;
            _dropCell = cell; InvalidateVisual(); e.Handled = true;
        });
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => { _dropCell = -1; InvalidateVisual(); });
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            var c = _dropCell; _dropCell = -1; InvalidateVisual();
            if (CalDrag.TaskId is { } id && c >= 0 && c < _cells.Count) TaskDropped?.Invoke(id, _cells[c], false);
            e.Handled = true;
        });
    }

    public DateTime SelectedDay { get; set; } = DateTime.Today;
    public Action<CalItem>? ItemActivated;
    public Action<DateTime>? DayClicked, CreateRequested, DayOpened;
    public Action<CalItem, DateTime, DateTime>? ItemMoved;

    public void Update(DateTime month, List<CalItem> items, CalendarSettings s)
    {
        _month = new DateTime(month.Year, month.Month, 1); _items = items; _s = s; _first = s.EffectiveFirstDay;
        _cols = s.ShowWeekends ? 7 : 5;
        var start = CalUi.StartOfWeek(_month, _first);
        _cells = [];
        var last = _month.AddMonths(1).AddDays(-1);
        var end = CalUi.StartOfWeek(last, _first).AddDays(6);
        for (var d = start; d <= end; d = d.AddDays(1))
            if (s.ShowWeekends || d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) _cells.Add(d);
        InvalidateVisual();
    }

    private int Weeks => Math.Max(1, (_cells.Count + _cols - 1) / _cols);
    private double Gutter => _s.ShowWeekNumbers ? 30 : 0;
    private double ColW => Math.Max(1, (Bounds.Width - Gutter) / _cols);
    private double CellH => Math.Max(60, (Bounds.Height - HeaderH) / Weeks);
    private int Capacity => Math.Max(1, (int)((CellH - NumH - FooterH) / RowH));

    private void Layout()
    {
        _chips = [];
        for (var w = 0; w < Weeks; w++)
        {
            var wk = _cells.Skip(w * _cols).Take(_cols).ToList();
            if (wk.Count == 0) continue;
            var rowEnds = new List<int>();
            var ordered = _items.Where(i => i.Start.Date <= wk[^1] && i.LastDay >= wk[0])
                .OrderByDescending(i => i.Banner).ThenBy(i => i.Start).ThenByDescending(i => i.End - i.Start).ToList();
            foreach (var it in ordered)
            {
                var c1 = wk.FindIndex(d => d >= it.Start.Date); if (c1 < 0 || it.Start.Date < wk[0]) c1 = 0;
                var c2 = wk.FindLastIndex(d => d <= it.LastDay); if (c2 < c1) continue;
                var row = rowEnds.FindIndex(e => e < c1);
                if (row < 0) { rowEnds.Add(c2); row = rowEnds.Count - 1; } else rowEnds[row] = c2;
                _chips.Add(new Chip { Item = it, Week = w, C1 = c1, C2 = c2, Row = row });
            }
        }
    }

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width; var h = Bounds.Height; var g = Gutter; var colW = ColW; var cellH = CellH; var cap = Capacity;
        ctx.DrawRectangle(CalUi.Panel, null, new Rect(0, 0, w, h));
        if (_cells.Count == 0) return;   // nessun Update ancora: niente da disegnare
        Layout();
        var line = new Pen(CalUi.Br("#E7DFCC"), 1);
        var today = DateTime.Today;

        // Intestazione con i nomi dei giorni.
        for (var c = 0; c < _cols && c < _cells.Count; c++)
        {
            var t = CalUi.Text(CalUi.DayName(_cells[c]).ToUpper(CalUi.Culture).TrimEnd('.'), 11, CalUi.Muted, FontWeight.SemiBold);
            ctx.DrawText(t, new Point(g + c * colW + colW / 2 - t.Width / 2, 8));
        }
        ctx.DrawLine(line, new Point(0, HeaderH - .5), new Point(w, HeaderH - .5));

        for (var i = 0; i < _cells.Count; i++)
        {
            var wk = i / _cols; var c = i % _cols; var day = _cells[i];
            var r = new Rect(g + c * colW, HeaderH + wk * cellH, colW, cellH);
            var other = day.Month != _month.Month;
            if (day == today) ctx.DrawRectangle(CalUi.Today, null, r);
            else if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) ctx.DrawRectangle(CalUi.Weekend, null, r);
            if (other) ctx.DrawRectangle(CalUi.Br("#FFFFFF", .55), null, r);
            if (day == SelectedDay && day != today) ctx.DrawRectangle(null, new Pen(CalUi.Br("#9C7434", .55), 1.5), r.Deflate(1), 4, 4);
            ctx.DrawLine(line, new Point(r.X, r.Bottom - .5), new Point(r.Right, r.Bottom - .5));
            ctx.DrawLine(line, new Point(r.X + .5, r.Y), new Point(r.X + .5, r.Bottom));

            var label = day.Day == 1 && !other || day == _cells[0] || (day.Day == 1)
                ? day.ToString("d MMM", CalUi.Culture).TrimEnd('.') : day.Day.ToString();
            var num = CalUi.Text(label, 12.5, day == today ? CalUi.White : other ? CalUi.Faint : CalUi.Ink, day == today ? FontWeight.Bold : FontWeight.SemiBold);
            if (day == today)
            {
                var pill = new Rect(r.X + 6, r.Y + 4, Math.Max(24, num.Width + 14), 22);
                ctx.DrawRectangle(CalUi.Accent, null, pill, 11, 11);
                ctx.DrawText(num, new Point(pill.Center.X - num.Width / 2, pill.Center.Y - num.Height / 2));
            }
            else ctx.DrawText(num, new Point(r.X + 10, r.Y + 7));
        }
        if (_s.ShowWeekNumbers)
            for (var wk = 0; wk < Weeks; wk++)
            {
                var t = CalUi.Text(CalUi.WeekNumber(_cells[Math.Min(wk * _cols + 3, _cells.Count - 1)]).ToString(), 10, CalUi.Faint, FontWeight.SemiBold);
                ctx.DrawText(t, new Point(g / 2 - t.Width / 2, HeaderH + wk * cellH + 9));
            }

        // Barre degli eventi.
        var hidden = new int[_cells.Count];
        foreach (var c in _chips)
        {
            if (c.Row >= cap) { for (var k = c.C1; k <= c.C2; k++) hidden[c.Week * _cols + k]++; continue; }
            c.Rect = new Rect(g + c.C1 * colW + 3, HeaderH + c.Week * cellH + NumH + c.Row * RowH, (c.C2 - c.C1 + 1) * colW - 6, RowH - 2);
            DrawChip(ctx, c);
        }
        for (var i = 0; i < hidden.Length; i++)
            if (hidden[i] > 0)
            {
                var wk = i / _cols; var cc = i % _cols;
                var t = CalUi.Text(string.Format(Stilo.Office.Core.Loc.T("cal.more"), hidden[i]), 10.5, CalUi.Accent, FontWeight.SemiBold);
                ctx.DrawText(t, new Point(g + cc * colW + 8, HeaderH + wk * cellH + cellH - FooterH));
            }

        if (_dropCell >= 0)
            ctx.DrawRectangle(CalUi.Br("#9C7434", .14), new Pen(CalUi.Accent, 2), new Rect(g + _dropCell % _cols * colW + 1, HeaderH + _dropCell / _cols * cellH + 1, colW - 2, cellH - 2), 6, 6);

        if (_moved && _drag is not null)
        {
            var idx = _cells.IndexOf(_hoverDay);
            if (idx >= 0) ctx.DrawRectangle(CalUi.Br("#9C7434", .12), new Pen(CalUi.Accent, 1.5), new Rect(g + idx % _cols * colW, HeaderH + idx / _cols * cellH, colW, cellH), 4, 4);
        }
    }

    private void DrawChip(DrawingContext ctx, Chip c)
    {
        var it = c.Item; var r = c.Rect; var col = CalUi.ColorOf(it.Color, _s.DefaultColor); var solid = new SolidColorBrush(col);
        using (ctx.PushOpacity(it.IsTask && it.Done ? .5 : 1))
        {
            if (it.IsTask)
            {
                ctx.DrawEllipse(it.Done ? solid : null, new Pen(solid, 1.5), new Point(r.X + 8, r.Center.Y), 4.5, 4.5);
                var t = CalUi.Text(it.Title, 11.5, CalUi.Ink, FontWeight.Medium, r.Width - 22);
                ctx.DrawText(t, new Point(r.X + 18, r.Center.Y - t.Height / 2));
                if (it.Done) ctx.DrawLine(new Pen(CalUi.Ink, 1), new Point(r.X + 18, r.Center.Y), new Point(r.X + 18 + Math.Min(t.Width, r.Width - 22), r.Center.Y));
            }
            else if (it.Banner)
            {
                ctx.DrawRectangle(solid, null, r, 5, 5);
                ctx.DrawText(CalUi.Text(it.Title, 11.5, CalUi.White, FontWeight.SemiBold, r.Width - 12), new Point(r.X + 6, r.Y + 2.5));
            }
            else
            {
                ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(34, col.R, col.G, col.B)), null, r, 5, 5);
                ctx.DrawRectangle(solid, null, new Rect(r.X, r.Y + 2, 3, r.Height - 4), 1.5, 1.5);
                var time = CalUi.Time(it.Start, _s);
                var tt = CalUi.Text(time, 10.5, CalUi.Muted, FontWeight.Medium);
                ctx.DrawText(tt, new Point(r.X + 7, r.Y + 3));
                var tx = r.X + 7 + tt.Width + 4;
                ctx.DrawText(CalUi.Text(it.Title, 11.5, CalUi.Ink, FontWeight.SemiBold, Math.Max(10, r.Right - tx - 4)), new Point(tx, r.Y + 2.5));
            }
        }
    }

    private int CellAt(Point p)
    {
        if (p.X < Gutter || p.Y < HeaderH) return -1;
        var c = (int)((p.X - Gutter) / ColW); var wk = (int)((p.Y - HeaderH) / CellH);
        var idx = wk * _cols + c;
        return c >= _cols || idx < 0 || idx >= _cells.Count ? -1 : idx;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var p = e.GetCurrentPoint(this);
        if (!p.Properties.IsLeftButtonPressed) return;
        if (Press(p.Position, e.ClickCount)) e.Pointer.Capture(this);
    }

    internal Rect? ChipOf(Guid id) => _chips.FirstOrDefault(c => c.Item.Id == id && c.Row < Capacity) is { } c ? c.Rect : null;

    internal bool Press(Point pt, int clickCount)
    {
        _press = pt; _moved = false; _drag = null;
        var chip = _chips.LastOrDefault(c => c.Row < Capacity && c.Rect.Contains(pt));
        var cell = CellAt(pt);
        if (chip is not null) { _drag = chip.Item; return true; }
        if (cell < 0) return false;
        var day = _cells[cell];
        SelectedDay = day; DayClicked?.Invoke(day);
        var inNumber = pt.Y - (HeaderH + cell / _cols * CellH) < NumH && pt.X - (Gutter + cell % _cols * ColW) < 70;
        if (clickCount >= 2) { if (inNumber) DayOpened?.Invoke(day); else CreateRequested?.Invoke(day); }
        InvalidateVisual();
        return false;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Drag(e.GetPosition(this));
    }

    internal void Drag(Point pt)
    {
        if (_drag is null) return;
        if (!_moved && (pt - _press).X * (pt - _press).X + (pt - _press).Y * (pt - _press).Y < 25) return;
        _moved = true;
        var cell = CellAt(pt); if (cell >= 0) _hoverDay = _cells[cell];
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
        Release();
    }

    internal void Release()
    {
        if (_drag is null) return;
        var it = _drag; var moved = _moved; var target = _hoverDay;
        _drag = null; _moved = false; InvalidateVisual();
        if (!moved) { ItemActivated?.Invoke(it); return; }
        if (target == default || target == it.Start.Date) return;
        var delta = target - it.Start.Date;
        ItemMoved?.Invoke(it, it.Start + delta, it.End + delta);
    }
}
