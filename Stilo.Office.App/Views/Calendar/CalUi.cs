using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Core.Calendar;

namespace Stilo.Office.App.Views.Calendar;

/// <summary>Voce disegnata nel calendario: un evento (occorrenza) o un'attività con scadenza.</summary>
public sealed class CalItem
{
    public Guid Id { get; init; }
    public bool IsTask { get; init; }
    public string Title { get; init; } = "";
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
    public bool AllDay { get; init; }
    public string Color { get; init; } = "";
    public bool Done { get; init; }
    public string Location { get; init; } = "";
    public bool HasReminder { get; init; }
    public bool HasLink { get; init; }
    public bool HasDocument { get; init; }
    public bool Recurring { get; init; }
    public DateTime LastDay => AllDay ? End.Date : (End.TimeOfDay == TimeSpan.Zero && End > Start ? End.Date.AddDays(-1) : End.Date);
    /// <summary>True se occupa l'intero giorno (o più) e va nella fascia «tutto il giorno».</summary>
    public bool Banner => AllDay || (!IsTask && (End - Start) >= TimeSpan.FromHours(24));
}

/// <summary>Colori e utilità di disegno condivisi dalle viste del calendario (tavolozza calda dell'app).</summary>
internal static class CalUi
{
    public static readonly string[] Palette =
        ["#9C7434", "#D9534F", "#E8833A", "#C9A227", "#5BA36B", "#2F9E8F", "#3B82C4", "#6C63D6", "#B35BB0", "#7A8590"];

    public static readonly IBrush Bg = Br("#FBF8F1"), Panel = Br("#FFFEFB"), Border = Br("#ECE5D6"), Grid = Br("#F1EBDD"),
        Ink = Br("#2B2417"), Muted = Br("#8A7F6A"), Faint = Br("#B9AE98"), Accent = Br("#9C7434"), AccentSoft = Br("#F3E9D2"),
        Now = Br("#E5484D"), Today = Br("#FFF7E0"), Weekend = Br("#FAF6EC"), OffHours = Br("#F7F2E6"), White = Brushes.White;

    public static SolidColorBrush Br(string hex, double alpha = 1)
    {
        var c = Color.Parse(hex);
        return new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * alpha), c.R, c.G, c.B));
    }

    public static Color ColorOf(string hex, string fallback = "#9C7434")
    {
        if (!string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex, out var c)) return c;
        return Color.Parse(fallback);
    }

    public static Typeface Face(FontWeight w = FontWeight.Normal) => new(FontFamily.Default, FontStyle.Normal, w);

    public static FormattedText Text(string s, double size, IBrush brush, FontWeight w = FontWeight.Normal, double maxWidth = double.PositiveInfinity, int maxLines = 1)
    {
        var f = new FormattedText(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face(w), size, brush)
        {
            Trimming = TextTrimming.CharacterEllipsis,
            MaxLineCount = maxLines,
        };
        if (!double.IsInfinity(maxWidth)) f.MaxTextWidth = Math.Max(1, maxWidth);
        return f;
    }

    public static CultureInfo Culture => Loc.Instance.Culture;

    public static string Hour(int h, CalendarSettings s)
    {
        if (s.Use24Hours) return $"{h:00}:00";
        var h12 = h % 12 == 0 ? 12 : h % 12;
        return $"{h12} {(h < 12 || h == 24 ? "AM" : "PM")}";
    }

    public static string Time(DateTime d, CalendarSettings s) =>
        d.ToString(s.Use24Hours ? "HH:mm" : "h:mm tt", Culture);

    public static DateTime StartOfWeek(DateTime d, DayOfWeek first)
    {
        var diff = ((int)d.DayOfWeek - (int)first + 7) % 7;
        return d.Date.AddDays(-diff);
    }

    public static string DayName(DateTime d, bool shortName = true) =>
        shortName ? Culture.DateTimeFormat.GetAbbreviatedDayName(d.DayOfWeek) : Culture.DateTimeFormat.GetDayName(d.DayOfWeek);

    public static int WeekNumber(DateTime d) =>
        Culture.Calendar.GetWeekOfYear(d, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);

    public static CalItem FromOccurrence(Occurrence o) => new()
    {
        Id = o.Entry.Id, Title = o.Entry.Title, Start = o.Start, End = o.End, AllDay = o.Entry.AllDay,
        Color = o.Entry.Color, Location = o.Entry.Location, HasReminder = o.Entry.Reminders.Count > 0,
        HasLink = o.Entry.Link != "", HasDocument = o.Entry.Document != "", Recurring = o.Entry.IsRecurring,
    };

    public static CalItem FromTask(CalendarTask t) => new()
    {
        Id = t.Id, IsTask = true, Title = t.Title, Start = t.Due!.Value,
        End = t.HasTime ? t.Due!.Value.AddMinutes(30) : t.Due!.Value.Date, AllDay = !t.HasTime,
        Color = t.Color, Done = t.Done, HasReminder = t.Reminders.Count > 0, HasLink = t.Link != "", HasDocument = t.Document != "",
    };

    public static IBrush ItemBrush(CalItem it, double alpha) => new SolidColorBrush(Color.FromArgb((byte)(255 * alpha), ColorOf(it.Color).R, ColorOf(it.Color).G, ColorOf(it.Color).B));
}

internal static class CalTheme
{
    /// <summary>Sostituisce l'azzurro/viola di sistema con l'oro di Stilo nei controlli di Fluent (toggle, radio, selezioni).</summary>
    public static void ApplyAccent(Avalonia.Controls.Control c)
    {
        var main = Color.Parse("#9C7434"); var dark = Color.Parse("#85622B"); var light = Color.Parse("#B58A45");
        c.Resources["SystemAccentColor"] = main; c.Resources["SystemAccentColorDark1"] = dark; c.Resources["SystemAccentColorLight1"] = light;
        c.Resources["SystemAccentColorDark2"] = dark; c.Resources["SystemAccentColorLight2"] = light;
        foreach (var (key, color) in new[] { ("AccentFillColorDefaultBrush", main), ("AccentFillColorSecondaryBrush", Color.FromArgb(230, main.R, main.G, main.B)), ("AccentFillColorTertiaryBrush", Color.FromArgb(200, main.R, main.G, main.B)),
                                              ("SystemControlHighlightAccentBrush", main), ("SystemControlForegroundAccentBrush", main), ("ToggleSwitchFillOn", main), ("ToggleSwitchFillOnPointerOver", dark), ("ToggleSwitchFillOnPressed", dark),
                                              ("RadioButtonOuterEllipseCheckedStroke", main), ("RadioButtonCheckGlyphFill", main), ("RadioButtonOuterEllipseCheckedStrokePointerOver", dark),
                                              ("ToggleButtonBackgroundChecked", main), ("ToggleButtonBackgroundCheckedPointerOver", dark), ("ToggleButtonBackgroundCheckedPressed", dark), ("ToggleButtonForegroundChecked", Colors.White),
                                              ("ToggleButtonForegroundCheckedPointerOver", Colors.White), ("ToggleButtonForegroundCheckedPressed", Colors.White), ("CheckBoxCheckBackgroundFillChecked", main), ("CheckBoxCheckBackgroundStrokeChecked", main) })
            c.Resources[key] = new SolidColorBrush(color);
    }
}
