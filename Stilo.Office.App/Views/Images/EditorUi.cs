using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Images;

/// <summary>Palette (crema e oro di Stilo Office) e piccoli costruttori di controlli condivisi dall'editor immagini.</summary>
internal static class EditorUi
{
    public const string Cream = "#FAF8F3", Surface = "#FFFEFB", Line = "#ECE5D6", Hover = "#F5F0E4",
        Gold = "#9C7434", GoldSoft = "#FBF5E6", Ink = "#1F2430", Muted = "#8A7F6A";

    public static IBrush Br(string hex) => new SolidColorBrush(Color.Parse(hex));

    public static string Tx(string key, string fallback)
    {
        var v = Loc.T(key);
        return v == key ? fallback : v;
    }

    /// <summary>Stili dei pulsanti dell'editor (classe «ie»; «active» = selezionato) e accento oro.</summary>
    public static void InstallStyles(Styles styles, IResourceDictionary resources)
    {
        var gold = Color.Parse(Gold);
        foreach (var key in new[] { "SystemAccentColor", "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3", "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3" })
            resources[key] = gold;
        foreach (var key in new[] { "AccentFillColorDefaultBrush", "AccentFillColorSecondaryBrush", "AccentFillColorTertiaryBrush", "SliderThumbBackground", "SliderThumbBackgroundPointerOver", "SliderThumbBackgroundPressed", "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed", "CheckBoxCheckBackgroundFillChecked", "CheckBoxCheckBackgroundFillCheckedPointerOver", "CheckBoxCheckBackgroundFillCheckedPressed", "CheckBoxCheckBackgroundStrokeChecked", "CheckBoxCheckBackgroundStrokeCheckedPointerOver", "CheckBoxCheckBackgroundStrokeCheckedPressed" })
            resources[key] = new SolidColorBrush(gold);

        var ie = new Style(x => x.OfType<Button>().Class("ie"));
        ie.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Br("Transparent")));
        ie.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, Br(Ink)));
        ie.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)));
        ie.Setters.Add(new Setter(Decorator.PaddingProperty, new Thickness(8, 5)));
        ie.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        ie.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 12.5));
        styles.Add(ie);
        var on = new Style(x => x.OfType<Button>().Class("ie").Class("active"));
        on.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, Br(Gold)));
        styles.Add(on);
        styles.Add(Presenter(x => x.OfType<Button>().Class("ie").Class(":pointerover").Template().OfType<ContentPresenter>(), Hover));
        styles.Add(Presenter(x => x.OfType<Button>().Class("ie").Class("active").Template().OfType<ContentPresenter>(), GoldSoft));
        var dis = new Style(x => x.OfType<Button>().Class("ie").Class(":disabled").Template().OfType<ContentPresenter>());
        dis.Setters.Add(new Setter(ContentPresenter.BackgroundProperty, Br("Transparent")));
        dis.Setters.Add(new Setter(Visual.OpacityProperty, 0.35));
        styles.Add(dis);
    }

    private static Style Presenter(Func<Selector?, Selector> sel, string bg)
    {
        var s = new Style(sel);
        s.Setters.Add(new Setter(ContentPresenter.BackgroundProperty, Br(bg)));
        return s;
    }

    public static Button IconButton(string pathData, string tip, Action click, double size = 18)
    {
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(pathData), Width = size, Height = size, Stretch = Stretch.Uniform,
            StrokeThickness = 1.7, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
        };
        var b = new Button
        {
            Content = path,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
        };
        b.Classes.Add("ie");
        ToolTip.SetTip(b, tip);
        b.Click += (_, _) => click();
        path.Bind(Avalonia.Controls.Shapes.Shape.StrokeProperty, b.GetObservable(TemplatedControl.ForegroundProperty));
        return b;
    }

    public static Button TextButton(string text, Action click)
    {
        var b = new Button { Content = text };
        b.Classes.Add("ie");
        b.Click += (_, _) => click();
        return b;
    }

    public static TextBlock Header(string text) => new()
    {
        Text = text.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.SemiBold, Foreground = Br(Gold),
        Margin = new Thickness(0, 2, 0, 0),
    };

    public static Control Divider() => new Border { Height = 1, Background = Br(Line), Margin = new Thickness(0, 4) };

    /// <summary>Riga «Etichetta: [slider] valore» come nella barra delle opzioni di PhotoCraft.</summary>
    public static (StackPanel row, Slider slider, TextBlock value) LabeledSlider(string label, double min, double max, double value, Action<double> set, double width = 110, string suffix = "")
    {
        var s = new Slider { Minimum = min, Maximum = max, Value = value, Width = width, VerticalAlignment = VerticalAlignment.Center , Height = 22 };
        var val = new TextBlock { Text = Math.Round(value) + suffix, FontSize = 12, Foreground = Br(Muted), MinWidth = 34, VerticalAlignment = VerticalAlignment.Center };
        s.PropertyChanged += (_, e) =>
        {
            if (e.Property != Avalonia.Controls.Primitives.RangeBase.ValueProperty) return;
            set(s.Value);
            val.Text = Math.Round(s.Value) + suffix;
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Br(Ink), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(s);
        row.Children.Add(val);
        return (row, s, val);
    }

    // Icone (tracciato 24×24, stile lineare)
    public const string IconBrush = "M18 3l3 3-9 9-3-3z M9 12c-3 0-4 2-4 4 0 1-1 2-2 2 4 2 8 1 8-3";
    public const string IconPencil = "M12 20h9 M16.5 3.5a2.1 2.1 0 013 3L7 19l-4 1 1-4z";
    public const string IconEraser = "M7 21h13 M5 13l8-8 6 6-8 8H8z";
    public const string IconFill = "M5 11l7-7 7 7-7 7z M20 15c0 2 1 3 1 4a1 1 0 01-2 0c0-1 1-2 1-4";
    public const string IconPicker = "M3 21l4-1 11-11-3-3L4 17z M14 6l4 4";
    public const string IconLine = "M5 19L19 5";
    public const string IconRect = "M4 6h16v12H4z";
    public const string IconEllipse = "M12 5a8 6 0 100 12 8 6 0 000-12z";
    public const string IconSelect = "M4 4h4 M10 4h4 M16 4h4 M4 20h4 M10 20h4 M16 20h4 M4 4v4 M4 10v4 M4 16v4 M20 4v4 M20 10v4 M20 16v4";
    public const string IconWand = "M4 20L15 9 M15 9l3 3 M18 3v3 M16.5 4.5h3 M5 6v2 M4 7h2 M20 15v2 M19 16h2";
    public const string IconMove = "M5 3l14 8-6 2-2 6z";
    public const string IconText = "M5 5h14 M12 5v14 M9 19h6";
    public const string IconCrop = "M6 2v14h14 M2 6h14v14";
    public const string IconPan = "M12 3v18 M3 12h18 M12 3l-3 3 M12 3l3 3 M12 21l-3-3 M12 21l3-3 M3 12l3-3 M3 12l3 3 M21 12l-3-3 M21 12l-3 3";
    public const string IconUndo = "M9 14L4 9l5-5 M4 9h10a6 6 0 010 12h-3";
    public const string IconRedo = "M15 14l5-5-5-5 M20 9H10a6 6 0 000 12h3";
    public const string IconZoomIn = "M11 4a7 7 0 100 14 7 7 0 000-14z M21 21l-5-5 M8 11h6 M11 8v6";
    public const string IconZoomOut = "M11 4a7 7 0 100 14 7 7 0 000-14z M21 21l-5-5 M8 11h6";
    public const string IconPlus = "M12 5v14 M5 12h14";
    public const string IconCopy = "M8 8h12v12H8z M4 16V4h12";
    public const string IconMerge = "M6 4v6a6 6 0 006 6 M18 4v6a6 6 0 01-6 6 M12 16v5";
    public const string IconTrash = "M4 7h16 M9 7V4h6v3 M6 7l1 13h10l1-13";
    public const string IconEye = "M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z M12 9a3 3 0 100 6 3 3 0 000-6z";
    public const string IconEyeOff = "M3 3l18 18 M10.6 6.1A9.5 9.5 0 0112 5c6 0 10 7 10 7a17 17 0 01-3 3.6 M6.5 6.8A17 17 0 002 12s4 7 10 7a9.6 9.6 0 004-.9";
    public const string IconLockAlpha = "M4 4h16v16H4z M4 4l16 16 M12 4l8 8 M4 12l8 8";
    public const string IconLock = "M6 11h12v9H6z M8 11V8a4 4 0 018 0v3";
    public const string IconSwap = "M8 4l-4 4 4 4 M4 8h12a4 4 0 014 4 M16 20l4-4-4-4 M20 16H8a4 4 0 01-4-4";
    public const string IconReset = "M4 4h9v9H4z M11 11h9v9h-9z";
}
