using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Project;

/// <summary>Colori e utilità di disegno del modulo Project (accento verde).</summary>
internal static class PUi
{
    public static readonly IBrush Bg = Br("#FFFFFF"), Panel = Br("#FFFFFF"), HeaderBg = Br("#F6F8F6"), Line = Br("#E7EBE7"), LineSoft = Br("#F0F3F0"),
        Ink = Br("#1F2A1F"), Muted = Br("#6B776B"), Faint = Br("#A4AEA4"), Accent = Br("#2F7D3E"), AccentDark = Br("#25652F"), AccentSoft = Br("#E7F3E9"),
        Select = Br("#EEF7F0"), Weekend = Br("#F7F8F7"), Today = Br("#E5484D"), Bar = Br("#1F6FD6"), BarSoft = Br("#CFE2FB"), Crit = Br("#C0392B"), CritSoft = Br("#F4CFCB"),
        Chip = Br("#EEF0EE"), White = Brushes.White, Late = Br("#FCE3DF"), Soon = Br("#FFF3CF");

    public static readonly string[] AvatarColors = ["#1F6FD6", "#C2410C", "#2F7D3E", "#7C3AED", "#B45309", "#0E7490", "#BE185D", "#4D7C0F"];

    /// <summary>Sostituisce l'azzurro di sistema con il verde di Project nei controlli di Fluent (cursore, selezioni).</summary>
    public static void ApplyAccent(Avalonia.Controls.Control c)
    {
        var main = Color.Parse("#2F7D3E"); var dark = Color.Parse("#25652F"); var light = Color.Parse("#3F9650");
        c.Resources["SystemAccentColor"] = main; c.Resources["SystemAccentColorDark1"] = dark; c.Resources["SystemAccentColorLight1"] = light;
        c.Resources["SystemAccentColorDark2"] = dark; c.Resources["SystemAccentColorLight2"] = light;
        foreach (var (key, color) in new[] { ("AccentFillColorDefaultBrush", main), ("AccentFillColorSecondaryBrush", Color.FromArgb(230, main.R, main.G, main.B)), ("AccentFillColorTertiaryBrush", Color.FromArgb(200, main.R, main.G, main.B)),
                                             ("SystemControlHighlightAccentBrush", main), ("SystemControlForegroundAccentBrush", main), ("SliderThumbBackground", main), ("SliderThumbBackgroundPointerOver", dark), ("SliderThumbBackgroundPressed", dark),
                                             ("SliderTrackValueFill", main), ("SliderTrackValueFillPointerOver", dark), ("SliderTrackValueFillPressed", dark),
                                             ("ToggleButtonBackgroundChecked", main), ("ToggleButtonBackgroundCheckedPointerOver", dark), ("ToggleButtonBackgroundCheckedPressed", dark), ("ToggleButtonForegroundChecked", Colors.White),
                                             ("ToggleButtonForegroundCheckedPointerOver", Colors.White), ("ToggleButtonForegroundCheckedPressed", Colors.White), ("CheckBoxCheckBackgroundFillChecked", main), ("CheckBoxCheckBackgroundStrokeChecked", main) })
            c.Resources[key] = new SolidColorBrush(color);
    }

    public static SolidColorBrush Br(string hex, double alpha = 1)
    {
        var c = Color.Parse(hex);
        return new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * alpha), c.R, c.G, c.B));
    }

    public static Typeface Face(FontWeight w = FontWeight.Normal) => new(FontFamily.Default, FontStyle.Normal, w);

    public static FormattedText Text(string s, double size, IBrush brush, FontWeight w = FontWeight.Normal, double maxWidth = double.PositiveInfinity)
    {
        var f = new FormattedText(s ?? "", Culture, FlowDirection.LeftToRight, Face(w), size, brush) { Trimming = TextTrimming.CharacterEllipsis, MaxLineCount = 1 };
        if (!double.IsInfinity(maxWidth)) f.MaxTextWidth = Math.Max(1, maxWidth);
        return f;
    }

    public static CultureInfo Culture => Loc.Instance.Culture;

    public static string Date(DateTime d) => d.ToString("d MMM yyyy", Culture);

    public static string Days(double n) => n.ToString("0.#", Culture) + " " + Loc.T("prj.unit.day");

    public static IBrush Avatar(int resourceId) => Br(AvatarColors[Math.Abs(resourceId) % AvatarColors.Length]);

    /// <summary>Disegna un cerchio con le iniziali (avatar di una risorsa).</summary>
    public static void DrawAvatar(DrawingContext dc, double cx, double cy, double r, IBrush fill, string initials)
    {
        dc.DrawEllipse(fill, null, new Point(cx, cy), r, r);
        var t = Text(initials, r * 0.9, White, FontWeight.SemiBold);
        dc.DrawText(t, new Point(cx - t.Width / 2, cy - t.Height / 2));
    }
}
