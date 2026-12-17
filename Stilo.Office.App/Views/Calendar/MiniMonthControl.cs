using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Stilo.Office.Core.Calendar;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>Mese in miniatura per spostarsi velocemente: oggi evidenziato, giorno scelto cerchiato, puntino sui giorni con impegni.</summary>
public sealed class MiniMonthControl : Control
{
    private const double HeadH = 40, DowH = 22;

    private DateTime _month = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private DateTime _selected = DateTime.Today;
    private HashSet<DateTime> _busy = [];
    private CalendarSettings _s = new();

    public Action<DateTime>? DateChosen;
    /// <summary>Chiede i giorni con impegni nell'intervallo [da, a).</summary>
    public Func<DateTime, DateTime, HashSet<DateTime>>? BusyDays;

    public void Update(DateTime selected, CalendarSettings s)
    {
        _s = s; _selected = selected.Date; _month = new DateTime(selected.Year, selected.Month, 1);
        Reload();
    }

    private void Reload()
    {
        var (from, to) = Range();
        _busy = BusyDays?.Invoke(from, to) ?? [];
        InvalidateVisual();
    }

    private (DateTime from, DateTime to) Range()
    {
        var start = CalUi.StartOfWeek(_month, _s.EffectiveFirstDay);
        return (start, start.AddDays(42));
    }

    protected override Size MeasureOverride(Size available)
    {
        var w = double.IsInfinity(available.Width) ? 280 : available.Width;
        return new Size(w, HeadH + DowH + 6 * Math.Min(34, w / 7));
    }

    private double CellW => Bounds.Width / 7;
    private double CellH => Math.Min(34, CellW);

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width; var cw = CellW; var ch = CellH;
        ctx.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, Bounds.Height));
        var title = CalUi.Text(char.ToUpper(_month.ToString("MMMM yyyy", CalUi.Culture)[0]) + _month.ToString("MMMM yyyy", CalUi.Culture)[1..], 15, CalUi.Ink, FontWeight.SemiBold);
        ctx.DrawText(title, new Point(6, 10));
        DrawArrow(ctx, new Point(w - 50, HeadH / 2), -1); DrawArrow(ctx, new Point(w - 16, HeadH / 2), 1);

        var start = CalUi.StartOfWeek(_month, _s.EffectiveFirstDay);
        for (var c = 0; c < 7; c++)
        {
            var t = CalUi.Text(CalUi.DayName(start.AddDays(c)).TrimEnd('.')[..1].ToUpper(CalUi.Culture), 10.5, CalUi.Faint, FontWeight.SemiBold);
            ctx.DrawText(t, new Point(c * cw + cw / 2 - t.Width / 2, HeadH + 2));
        }
        var today = DateTime.Today;
        for (var i = 0; i < 42; i++)
        {
            var day = start.AddDays(i); var r = i / 7; var c = i % 7;
            var center = new Point(c * cw + cw / 2, HeadH + DowH + r * ch + ch / 2);
            var other = day.Month != _month.Month;
            var inWeek = day >= CalUi.StartOfWeek(_selected, _s.EffectiveFirstDay) && day < CalUi.StartOfWeek(_selected, _s.EffectiveFirstDay).AddDays(7);
            if (inWeek) ctx.DrawRectangle(CalUi.Br("#F3E9D2", .55), null, new Rect(c * cw + 1, HeadH + DowH + r * ch + 2, cw - 2, ch - 4), 8, 8);
            if (day == today) ctx.DrawEllipse(CalUi.Accent, null, center, Math.Min(cw, ch) / 2 - 3, Math.Min(cw, ch) / 2 - 3);
            else if (day == _selected) ctx.DrawEllipse(null, new Pen(CalUi.Accent, 1.5), center, Math.Min(cw, ch) / 2 - 3, Math.Min(cw, ch) / 2 - 3);
            var n = CalUi.Text(day.Day.ToString(), 12.5, day == today ? CalUi.White : other ? CalUi.Faint : CalUi.Ink, day == today || day == _selected ? FontWeight.Bold : FontWeight.Normal);
            ctx.DrawText(n, new Point(center.X - n.Width / 2, center.Y - n.Height / 2 - 1));
            if (_busy.Contains(day.Date)) ctx.DrawEllipse(day == today ? CalUi.White : CalUi.Accent, null, new Point(center.X, center.Y + 10), 1.6, 1.6);
        }
    }

    private static void DrawArrow(DrawingContext ctx, Point c, int dir)
    {
        var p = new Pen(CalUi.Muted, 1.8, lineCap: PenLineCap.Round);
        ctx.DrawLine(p, new Point(c.X - 3 * dir, c.Y - 5), new Point(c.X + 3 * dir, c.Y));
        ctx.DrawLine(p, new Point(c.X + 3 * dir, c.Y), new Point(c.X - 3 * dir, c.Y + 5));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var p = e.GetCurrentPoint(this);
        if (!p.Properties.IsLeftButtonPressed) return;
        var pt = p.Position;
        if (pt.Y < HeadH)
        {
            if (pt.X > Bounds.Width - 70) { _month = _month.AddMonths(pt.X > Bounds.Width - 33 ? 1 : -1); Reload(); }
            return;
        }
        if (pt.Y < HeadH + DowH) return;
        var c = Math.Clamp((int)(pt.X / CellW), 0, 6); var r = Math.Clamp((int)((pt.Y - HeadH - DowH) / CellH), 0, 5);
        var day = CalUi.StartOfWeek(_month, _s.EffectiveFirstDay).AddDays(r * 7 + c);
        _selected = day; DateChosen?.Invoke(day);
        if (day.Month != _month.Month) { _month = new DateTime(day.Year, day.Month, 1); Reload(); } else InvalidateVisual();
    }
}
