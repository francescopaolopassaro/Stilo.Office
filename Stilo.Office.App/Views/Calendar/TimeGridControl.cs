using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Core.Calendar;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>
/// Griglia oraria per le viste Giorno e Settimana: ore sul lato, colonne per giorno, riga rossa dell'ora attuale,
/// eventi affiancati se si sovrappongono; trascinando si crea, si sposta o si ridimensiona (bordo inferiore).
/// </summary>
public sealed class TimeGridControl : Control
{
    public const double Gutter = 58;

    private enum Mode { None, Create, Move, Resize }

    private sealed class Box { public CalItem Item = null!; public Rect Rect; }

    private IReadOnlyList<DateTime> _days = [];
    private List<CalItem> _items = [];
    private CalendarSettings _s = new();
    private Mode _mode;
    private CalItem? _drag;
    private Point _press;
    private bool _moved;
    private double _grabMin;
    private DateTime _pStart, _pEnd;
    private int _createDay;
    private double _createAnchorMin;

    public Action<Guid, DateTime, bool>? TaskDropped;
    private (int day, double min)? _drop;

    public TimeGridControl()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => { _drop = null; InvalidateVisual(); });
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        if (CalDrag.TaskId is null || _days.Count == 0) { e.DragEffects = DragDropEffects.None; return; }
        var p = e.GetPosition(this);
        e.DragEffects = p.X >= Gutter ? DragDropEffects.Move : DragDropEffects.None;
        _drop = p.X >= Gutter ? (DayAt(p.X), Snap(MinutesAt(p.Y))) : null;
        InvalidateVisual(); e.Handled = true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var d = _drop; _drop = null; InvalidateVisual();
        if (CalDrag.TaskId is { } id && d is { } t) TaskDropped?.Invoke(id, _days[t.day].Date.AddMinutes(t.min), true);
        e.Handled = true;
    }

    public Guid? SelectedId { get; set; }
    public Action<CalItem>? ItemActivated;
    public Action<DateTime, DateTime>? CreateRequested;
    public Action<CalItem, DateTime, DateTime>? ItemMoved;

    public double HourHeight => _s.HourHeight;
    public double TotalHeight => 24 * _s.HourHeight;

    public void Update(IReadOnlyList<DateTime> days, List<CalItem> items, CalendarSettings s)
    {
        _days = days; _items = items; _s = s;
        InvalidateMeasure(); InvalidateVisual();
    }

    public double YOf(DateTime t) => (t - t.Date).TotalMinutes / 60.0 * _s.HourHeight;

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 600 : available.Width, TotalHeight);

    private double ColW => _days.Count == 0 ? 1 : Math.Max(1, (Bounds.Width - Gutter) / _days.Count);

    private List<Box> BuildBoxes()
    {
        var boxes = new List<Box>();
        var colW = ColW; var hh = _s.HourHeight;
        for (var d = 0; d < _days.Count; d++)
        {
            var day = _days[d].Date; var next = day.AddDays(1);
            var seg = new List<(CalItem it, DateTime s, DateTime e)>();
            foreach (var it in _items)
            {
                if (it.Banner) continue;
                var s = it.Start < day ? day : it.Start;
                var e = it.End > next ? next : it.End;
                if (it.Start >= next || (it.End <= day && !(it.End == it.Start && it.Start >= day))) continue;
                if (e - s < TimeSpan.FromMinutes(20)) e = s + TimeSpan.FromMinutes(20);
                seg.Add((it, s, e));
            }
            seg.Sort((a, b) => a.s != b.s ? a.s.CompareTo(b.s) : b.e.CompareTo(a.e));

            // Colonne dentro ogni gruppo di eventi sovrapposti.
            var cluster = new List<(CalItem it, DateTime s, DateTime e, int col)>();
            DateTime clusterEnd = DateTime.MinValue;
            void Flush()
            {
                if (cluster.Count == 0) return;
                var cols = cluster.Max(c => c.col) + 1;
                foreach (var c in cluster)
                {
                    var x = Gutter + d * colW + 2 + (colW - 6) * c.col / cols;
                    var w = (colW - 6) / cols - (cols > 1 ? 2 : 0);
                    var y1 = (c.s - day).TotalMinutes / 60 * hh;
                    var y2 = (c.e - day).TotalMinutes / 60 * hh;
                    boxes.Add(new Box { Item = c.it, Rect = new Rect(x, y1 + 1, Math.Max(8, w), Math.Max(16, y2 - y1 - 2)) });
                }
                cluster.Clear();
            }
            var colEnds = new List<DateTime>();
            foreach (var (it, s, e) in seg)
            {
                if (s >= clusterEnd) { Flush(); colEnds.Clear(); }
                var col = colEnds.FindIndex(ce => ce <= s);
                if (col < 0) { colEnds.Add(e); col = colEnds.Count - 1; } else colEnds[col] = e;
                cluster.Add((it, s, e, col));
                if (e > clusterEnd) clusterEnd = e;
            }
            Flush();
        }
        return boxes;
    }

    // ── Disegno ──────────────────────────────────────────────────────────────────────────

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width; var h = TotalHeight; var hh = _s.HourHeight; var colW = ColW;
        ctx.DrawRectangle(CalUi.Panel, null, new Rect(0, 0, w, h));

        // Fasce colorate: fuori orario di lavoro, oggi, fine settimana.
        var today = DateTime.Today;
        for (var d = 0; d < _days.Count; d++)
        {
            var x = Gutter + d * colW; var day = _days[d];
            if (day.Date == today) ctx.DrawRectangle(CalUi.Today, null, new Rect(x, 0, colW, h));
            else if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) ctx.DrawRectangle(CalUi.Weekend, null, new Rect(x, 0, colW, h));
            if (_s.DayStartHour > 0) ctx.DrawRectangle(CalUi.OffHours, null, new Rect(x, 0, colW, _s.DayStartHour * hh), 0, 0);
            if (_s.DayEndHour < 24) ctx.DrawRectangle(CalUi.OffHours, null, new Rect(x, _s.DayEndHour * hh, colW, h - _s.DayEndHour * hh));
            if (day.Date == today)
            {   // l'oggi resta riconoscibile anche nelle fasce fuori orario
                ctx.DrawRectangle(CalUi.Br("#FFF1C9", .35), null, new Rect(x, 0, colW, h));
            }
        }

        // Linee orarie e suddivisioni.
        var line = new Pen(CalUi.Br("#E7DFCC"), 1);
        var sub = new Pen(CalUi.Br("#F0E9D8"), 1, new DashStyle([2, 3], 0));
        for (var hr = 0; hr <= 24; hr++)
        {
            var y = Math.Round(hr * hh) + .5;
            ctx.DrawLine(line, new Point(Gutter - 6, y), new Point(w, y));
            if (hr < 24 && hr > 0) ctx.DrawText(CalUi.Text(CalUi.Hour(hr, _s), 10.5, CalUi.Muted, maxWidth: Gutter - 12),
                new Point(Gutter - 10 - CalUi.Text(CalUi.Hour(hr, _s), 10.5, CalUi.Muted).Width, y - 7));
            if (hr < 24 && _s.SlotMinutes < 60)
                for (var m = _s.SlotMinutes; m < 60; m += _s.SlotMinutes)
                    ctx.DrawLine(sub, new Point(Gutter, Math.Round((hr + m / 60.0) * hh) + .5), new Point(w, Math.Round((hr + m / 60.0) * hh) + .5));
        }
        for (var d = 0; d <= _days.Count; d++)
            ctx.DrawLine(line, new Point(Math.Round(Gutter + d * colW) + .5, 0), new Point(Math.Round(Gutter + d * colW) + .5, h));

        // Eventi.
        foreach (var b in BuildBoxes()) DrawBox(ctx, b.Item, b.Rect, SelectedId == b.Item.Id, false);

        // Anteprima di creazione / spostamento.
        if (_mode != Mode.None && _moved)
        {
            var di = _days.ToList().FindIndex(x => x.Date == _pStart.Date);
            if (di >= 0)
            {
                var r = new Rect(Gutter + di * colW + 2, YOf(_pStart), colW - 6, Math.Max(16, (_pEnd - _pStart).TotalMinutes / 60 * hh));
                if (_mode == Mode.Create)
                {
                    ctx.DrawRectangle(CalUi.Br(_s.DefaultColor, .25), new Pen(CalUi.Br(_s.DefaultColor), 1.5), r, 6, 6);
                    ctx.DrawText(CalUi.Text(CalUi.Time(_pStart, _s) + " – " + CalUi.Time(_pEnd, _s), 11, CalUi.Ink, FontWeight.SemiBold, r.Width - 10), new Point(r.X + 8, r.Y + 4));
                }
                else if (_drag is { } it) DrawBox(ctx, it, r, true, true);
            }
        }

        if (_drop is { } dp && CalDrag.TaskId is not null)
        {
            var r = new Rect(Gutter + dp.day * colW + 2, dp.min / 60 * hh, colW - 6, 26);
            var c = CalUi.ColorOf(CalDrag.Color, _s.DefaultColor);
            ctx.DrawRectangle(CalUi.White, new Pen(new SolidColorBrush(c), 2), r, 7, 7);
            ctx.DrawText(CalUi.Text(CalUi.Time(_days[dp.day].Date.AddMinutes(dp.min), _s) + "  " + CalDrag.Title, 11.5, CalUi.Ink, FontWeight.SemiBold, r.Width - 12), new Point(r.X + 7, r.Y + 5));
        }

        // Ora attuale.
        if (_s.ShowNowLine)
        {
            var di = _days.ToList().FindIndex(x => x.Date == today);
            var now = DateTime.Now; var ny = Math.Round(YOf(now)) + .5;
            var red = new Pen(CalUi.Now, 2);
            ctx.DrawLine(new Pen(CalUi.Br("#E5484D", .35), 1), new Point(Gutter, ny), new Point(w, ny));
            if (di >= 0)
            {
                var x1 = Gutter + di * colW;
                ctx.DrawLine(red, new Point(x1, ny), new Point(x1 + colW, ny));
                ctx.DrawEllipse(CalUi.Now, null, new Point(x1, ny), 5, 5);
            }
            var label = CalUi.Text(CalUi.Time(now, _s), 10, CalUi.White, FontWeight.Bold);
            var pill = new Rect(Gutter - label.Width - 18, ny - 9, label.Width + 12, 18);
            ctx.DrawRectangle(CalUi.Now, null, pill, 9, 9);
            ctx.DrawText(label, new Point(pill.X + 6, pill.Y + 3));
        }
    }

    private void DrawBox(DrawingContext ctx, CalItem it, Rect r, bool selected, bool ghost)
    {
        var col = CalUi.ColorOf(it.Color, _s.DefaultColor);
        var solid = new SolidColorBrush(col);
        var dim = it.IsTask && it.Done;
        using (ctx.PushOpacity(ghost ? .85 : dim ? .55 : 1))
        {
            if (it.IsTask)
            {
                ctx.DrawRectangle(CalUi.White, new Pen(solid, selected ? 2 : 1.4), r, 7, 7);
                var cy = r.Y + Math.Min(11, r.Height / 2);
                ctx.DrawEllipse(it.Done ? solid : null, new Pen(solid, 1.6), new Point(r.X + 12, cy), 5, 5);
                var t = CalUi.Text(it.Title, 11.5, CalUi.Ink, FontWeight.SemiBold, r.Width - 30);
                ctx.DrawText(t, new Point(r.X + 22, cy - 8));
                if (it.Done) ctx.DrawLine(new Pen(CalUi.Ink, 1), new Point(r.X + 22, cy), new Point(r.X + 22 + Math.Min(t.Width, r.Width - 30), cy));
                return;
            }
            ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(selected ? (byte)70 : (byte)42, col.R, col.G, col.B)),
                selected ? new Pen(solid, 1.5) : null, r, 7, 7);
            ctx.DrawRectangle(solid, null, new Rect(r.X, r.Y + 2, 4, Math.Max(4, r.Height - 4)), 2, 2);
            using (ctx.PushClip(r))
            {
                var tw = r.Width - 14;
                var title = CalUi.Text(it.Title, 12, CalUi.Ink, FontWeight.SemiBold, tw, r.Height >= 50 ? 2 : 1);
                ctx.DrawText(title, new Point(r.X + 9, r.Y + 3));
                if (r.Height >= 38)
                {
                    var y = r.Y + 3 + title.Height + 1;
                    var when = CalUi.Time(it.Start, _s) + " – " + CalUi.Time(it.End, _s);
                    ctx.DrawText(CalUi.Text(when, 10.5, CalUi.Muted, maxWidth: tw), new Point(r.X + 9, y));
                    if (it.Location != "" && r.Height >= 62) ctx.DrawText(CalUi.Text(it.Location, 10.5, CalUi.Muted, maxWidth: tw), new Point(r.X + 9, y + 14));
                }
            }
        }
    }

    // ── Interazione ──────────────────────────────────────────────────────────────────────

    private double MinutesAt(double y) => Math.Clamp(y / _s.HourHeight * 60, 0, 24 * 60);
    private double Snap(double min) => Math.Round(min / _s.SnapMinutes) * _s.SnapMinutes;
    private int DayAt(double x) => _days.Count == 0 ? 0 : Math.Clamp((int)((x - Gutter) / ColW), 0, _days.Count - 1);

    private Box? HitBox(Point p) => BuildBoxes().LastOrDefault(b => b.Rect.Contains(p));

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var p = e.GetCurrentPoint(this);
        if (!p.Properties.IsLeftButtonPressed) return;
        if (Press(p.Position, e.ClickCount)) e.Pointer.Capture(this);
    }

    internal Rect? BoxOf(Guid id) => BuildBoxes().FirstOrDefault(b => b.Item.Id == id)?.Rect;

    /// <summary>Inizio di un gesto (premuto il tasto). True se il gesto è in corso e il puntatore va catturato.</summary>
    internal bool Press(Point pt, int clickCount)
    {
        if (_days.Count == 0 || pt.X < Gutter) return false;
        _press = pt; _moved = false;
        var hit = HitBox(pt);
        if (hit is not null)
        {
            _drag = hit.Item; _pStart = _drag.Start; _pEnd = _drag.End;
            _mode = !_drag.IsTask && pt.Y > hit.Rect.Bottom - 7 ? Mode.Resize : Mode.Move;
            _grabMin = MinutesAt(pt.Y) - (hit.Item.Start - hit.Item.Start.Date).TotalMinutes;
            if (hit.Item.Start.Date != _days[DayAt(pt.X)].Date) _grabMin = MinutesAt(pt.Y);
        }
        else
        {
            if (clickCount >= 2)
            {
                var day = _days[DayAt(pt.X)].Date;
                var s = day.AddMinutes(Snap(MinutesAt(pt.Y)));
                CreateRequested?.Invoke(s, s.AddMinutes(_s.DefaultDurationMinutes));
                return false;
            }
            _mode = Mode.Create; _createDay = DayAt(pt.X); _createAnchorMin = Snap(MinutesAt(pt.Y)); _drag = null;
        }
        return true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Drag(e.GetPosition(this));
    }

    internal void Drag(Point pt)
    {
        if (_mode == Mode.None)
        {
            var hit = pt.X >= Gutter ? HitBox(pt) : null;
            Cursor = hit is null ? null : !hit.Item.IsTask && pt.Y > hit.Rect.Bottom - 7 ? new Cursor(StandardCursorType.SizeNorthSouth) : new Cursor(StandardCursorType.Hand);
            return;
        }
        if (!_moved && (pt - _press).X * (pt - _press).X + (pt - _press).Y * (pt - _press).Y < 16) return;
        _moved = true;
        var day = _days[DayAt(pt.X)].Date;
        var m = Snap(MinutesAt(pt.Y));
        switch (_mode)
        {
            case Mode.Create:
            {
                var d0 = _days[_createDay].Date;
                var a = d0.AddMinutes(_createAnchorMin); var b = day.AddMinutes(m);
                if (b == a) b = a.AddMinutes(_s.SnapMinutes);
                (_pStart, _pEnd) = a <= b ? (a, b) : (b, a);
                break;
            }
            case Mode.Move when _drag is { } it:
            {
                var dur = it.End - it.Start;
                var startMin = Math.Max(0, Snap(MinutesAt(pt.Y) - _grabMin));
                _pStart = day.AddMinutes(Math.Min(startMin, 24 * 60 - _s.SnapMinutes)); _pEnd = _pStart + dur;
                break;
            }
            case Mode.Resize when _drag is { } it:
            {
                var end = it.Start.Date.AddMinutes(Math.Max(Snap(MinutesAt(pt.Y)), (it.Start - it.Start.Date).TotalMinutes + _s.SnapMinutes));
                _pStart = it.Start; _pEnd = end;
                break;
            }
        }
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
        if (_mode == Mode.None) return;
        var mode = _mode; var it = _drag; var moved = _moved; var s = _pStart; var en = _pEnd;
        _mode = Mode.None; _drag = null; _moved = false;
        InvalidateVisual();
        if (mode == Mode.Create) { if (moved) CreateRequested?.Invoke(s, en); return; }
        if (it is null) return;
        if (!moved) { SelectedId = it.Id; ItemActivated?.Invoke(it); return; }
        ItemMoved?.Invoke(it, s, en);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_mode == Mode.None) Cursor = null;
    }
}
