using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Quando si apre Project: prima si sceglie il tipo di progetto, poi si impostano nome, data, valuta e budget.</summary>
public sealed class ProjectWizard : UserControl
{
    private static readonly (string Kind, string Icon, string Color)[] Cards =
    [
        ("blank", "M6 3h9l4 4v14H6z M15 3v4h4", "#64748B"),
        ("software", "M8 8l-4 4 4 4 M16 8l4 4-4 4 M13 6l-2 12", "#1F6FD6"),
        ("marketing", "M4 14V10l12-5v14L4 14z M16 9h3a2 2 0 010 6h-3 M6 14l1 5h3l-1-4", "#BE185D"),
        ("event", "M5 5h14v15H5z M5 10h14 M9 3v4 M15 3v4", "#D9822B"),
        ("sample", "M4 5h16 M4 12h11 M4 19h7 M17 12l3 3-3 3", "#2F7D3E"),
        ("open", "M3 7h6l2 2h10v10H3z M12 11v6 M9 14l3-3 3 3", "#0E7490"),
    ];

    private readonly Grid _root = new() { Background = PUi.HeaderBg, RowDefinitions = new RowDefinitions("Auto,*") };
    private string _kind = "blank";

    /// <summary>L'utente ha confermato: va creato il progetto.</summary>
    public event Action<NewProjectOptions>? Created;

    public ProjectWizard()
    {
        PUi.ApplyAccent(this);
        var bar = new Border { Background = PUi.Accent, Height = 44, Padding = new Thickness(18, 0), Child = new TextBlock { Text = Loc.T("mod.project"), Foreground = Brushes.White, FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center } };
        _root.Children.Add(bar);
        Content = _root;
        ShowTypes();
    }

    private void SetBody(Control c)
    {
        for (var i = _root.Children.Count - 1; i >= 1; i--) _root.Children.RemoveAt(i);
        Grid.SetRow(c, 1);
        _root.Children.Add(c);
    }

    private static Control Title(string key, string? sub)
    {
        var s = new StackPanel { Spacing = 4, Margin = new Thickness(0, 34, 0, 22), HorizontalAlignment = HorizontalAlignment.Center };
        s.Children.Add(new TextBlock { Text = Loc.T(key), FontSize = 28, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
        if (sub != null) s.Children.Add(new TextBlock { Text = Loc.T(sub), FontSize = 14, Foreground = PUi.Muted, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 640, TextAlignment = TextAlignment.Center });
        return s;
    }

    private static readonly Dictionary<string, string[]> Tags = new()
    {
        ["blank"] = ["#64748B"], ["software"] = ["#1F6FD6", "#7C3AED", "#2F7D3E"], ["marketing"] = ["#BE185D", "#C2410C", "#1F6FD6"], ["event"] = ["#D9822B", "#BE185D"], ["sample"] = ["#2F7D3E", "#2F7D3E"], ["open"] = ["#0E7490", "#0E7490"],
    };

    private static Color Alpha(string hex, byte a) { var c = Color.Parse(hex); return Color.FromArgb(a, c.R, c.G, c.B); }

    private static IBrush Tint(string color, double a) => PUi.Br(color, a);

    private static Border Chip(string text, string color) => new()
    {
        Background = Tint(color, 0.13), CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 2), Margin = new Thickness(0, 0, 6, 0),
        Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeight.Medium, Foreground = PUi.Br(color) },
    };

    private Control KindCard((string Kind, string Icon, string Color) c)
    {
        var (kind, icon, color) = c;
        var tile = new Border
        {
            Width = 58, Height = 58, CornerRadius = new CornerRadius(14), HorizontalAlignment = HorizontalAlignment.Left,
            Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Alpha(color, 60), 0), new GradientStop(Alpha(color, 110), 1) } },
            Child = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(icon), Stroke = PUi.Br(color), StrokeThickness = 1.8, Width = 28, Height = 28, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round },
        };
        var tags = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        var colors = Tags[kind];
        for (var i = 0; i < colors.Length; i++) tags.Children.Add(Chip(Loc.T($"prj.wiz.tag.{kind}.{i + 1}"), colors[i]));
        var body = new StackPanel { Spacing = 7 };
        body.Children.Add(tile);
        body.Children.Add(new TextBlock { Text = Loc.T("prj.wiz.type." + kind), FontSize = 18, FontWeight = FontWeight.SemiBold, Foreground = PUi.Ink, Margin = new Thickness(0, 6, 0, 0) });
        body.Children.Add(new TextBlock { Text = Loc.T("prj.wiz.type." + kind + ".desc"), FontSize = 12.5, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap, MinHeight = 54 });
        body.Children.Add(tags);
        var layer = new Grid();
        layer.Children.Add(body);
        if (kind == "sample")
            layer.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Background = Tint("#2F7D3E", 0.1), BorderBrush = Tint("#2F7D3E", 0.5), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 2),
                Child = new TextBlock { Text = Loc.T("prj.wiz.recommended").ToUpperInvariant(), FontSize = 10, FontWeight = FontWeight.SemiBold, Foreground = PUi.Br("#2F7D3E") } });
        var card = new Border
        {
            Width = 236, Margin = new Thickness(0, 0, 18, 18), Padding = new Thickness(20, 18, 20, 16), CornerRadius = new CornerRadius(16), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            BorderBrush = PUi.Line, BorderThickness = new Thickness(1), Child = layer,
            Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 1, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative), GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(Colors.White, 0.45), new GradientStop(Alpha(color, 30), 1) } },
            BoxShadow = new BoxShadows(new BoxShadow { OffsetX = 0, OffsetY = 4, Blur = 18, Color = Color.FromArgb(26, 20, 40, 30) }),
        };
        card.PointerEntered += (_, _) => card.BorderBrush = PUi.Br(color, 0.6);
        card.PointerExited += (_, _) => card.BorderBrush = PUi.Line;
        card.PointerPressed += async (_, e) =>
        {
            if (!e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) return;
            if (kind == "open") { var res = await ProjectImport.OpenOrImportAsync(this); if (res is { } x) _importNote.Text = x.Message; return; }
            _kind = kind; ShowDetails();
        };
        return card;
    }

    /// <summary>Grafica vettoriale dietro il titolo: curve di livello, rete di nodi e punti, in verde molto tenue.</summary>
    private static Control Backdrop()
    {
        var g = new Grid { IsHitTestVisible = false };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumnSpan(g, 2);
        var c = new Canvas { ClipToBounds = true };
        g.Children.Add(c);
        IBrush G(double a) => PUi.Br("#2F7D3E", a);
        // curve di livello (onde) che attraversano la testata
        for (var i = 0; i < 9; i++)
        {
            var y = 40 + i * 24;
            var d = $"M-20,{y + 60} C 120,{y - 30} 260,{y + 110} 420,{y + 30} S 700,{y - 40} 900,{y + 40} S 1200,{y + 90} 1500,{y - 10}";
            c.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(d), Stroke = G(0.07 + (i % 3) * 0.02), StrokeThickness = 1 });
        }
        // rete di nodi collegati, a sinistra
        var nodes = new (double X, double Y, double R)[] { (46, 70, 3), (110, 120, 5), (70, 190, 3), (170, 60, 3), (190, 170, 6), (250, 110, 3), (130, 240, 4), (300, 220, 3), (330, 60, 4), (40, 130, 2.5) };
        var edges = new (int A, int B)[] { (0, 1), (1, 3), (1, 2), (1, 4), (3, 5), (4, 5), (4, 6), (5, 8), (4, 7), (0, 9), (9, 1), (2, 6) };
        foreach (var (a, b) in edges)
            c.Children.Add(new Avalonia.Controls.Shapes.Line { StartPoint = new Point(nodes[a].X, nodes[a].Y), EndPoint = new Point(nodes[b].X, nodes[b].Y), Stroke = G(0.22), StrokeThickness = 1 });
        foreach (var (x, y, rad) in nodes)
        {
            var halo = new Ellipse { Width = rad * 4, Height = rad * 4, Fill = G(0.07) }; Canvas.SetLeft(halo, x - rad * 2); Canvas.SetTop(halo, y - rad * 2); c.Children.Add(halo);
            var e = new Ellipse { Width = rad * 2, Height = rad * 2, Fill = G(0.45) }; Canvas.SetLeft(e, x - rad); Canvas.SetTop(e, y - rad); c.Children.Add(e);
        }
        var ring = new Ellipse { Width = 64, Height = 64, Stroke = G(0.3), StrokeThickness = 1.2, StrokeDashArray = [2, 3] }; Canvas.SetLeft(ring, 158); Canvas.SetTop(ring, 138); c.Children.Add(ring);
        // griglia di puntini
        for (var gx = 0; gx < 14; gx++) for (var gy = 0; gy < 6; gy++)
            { var d = new Ellipse { Width = 2.4, Height = 2.4, Fill = G(0.22) }; Canvas.SetLeft(d, 470 + gx * 15); Canvas.SetTop(d, 18 + gy * 15); c.Children.Add(d); }
        // rombi e cerchi sparsi
        foreach (var (x, y) in new[] { (420.0, 230.0), (560.0, 250.0), (720.0, 214.0) })
        {
            var ring2 = new Ellipse { Width = 14, Height = 14, Stroke = G(0.3), StrokeThickness = 1.2 }; Canvas.SetLeft(ring2, x); Canvas.SetTop(ring2, y); c.Children.Add(ring2);
        }
        return g;
    }

    /// <summary>Illustrazione della testata: finestra con barre di Gantt, collegamenti e schede persona.</summary>
    private static Control Hero()
    {
        var c = new Canvas { Width = 470, Height = 250 };
        void Dot(double x, double y, double r, double a) { var e = new Ellipse { Width = r * 2, Height = r * 2, Fill = PUi.Br("#2F7D3E", a) }; Canvas.SetLeft(e, x - r); Canvas.SetTop(e, y - r); c.Children.Add(e); }
        for (var i = 0; i < 6; i++) Dot(20 + i * 11, 20 + (i % 3) * 9, 1.6, 0.35);
        var win = new Border { Width = 330, Height = 190, Background = Brushes.White, CornerRadius = new CornerRadius(12), BorderBrush = PUi.Br("#2F7D3E", 0.25), BorderThickness = new Thickness(1), BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 8, Blur = 28, Color = Color.FromArgb(40, 20, 60, 40) }) };
        Canvas.SetLeft(win, 70); Canvas.SetTop(win, 34); c.Children.Add(win);
        for (var i = 0; i < 3; i++) { var d = new Ellipse { Width = 8, Height = 8, Fill = PUi.Br("#CBD5CB") }; Canvas.SetLeft(d, 86 + i * 14); Canvas.SetTop(d, 46); c.Children.Add(d); }
        var bars = new (double X, double W)[] { (150, 70), (190, 90), (236, 64), (272, 96), (214, 52) };
        for (var i = 0; i < bars.Length; i++)
        {
            var y = 76 + i * 28;
            var line = new Border { Width = 56, Height = 6, CornerRadius = new CornerRadius(3), Background = PUi.Br("#DDE4DD") }; Canvas.SetLeft(line, 86); Canvas.SetTop(line, y + 3); c.Children.Add(line);
            var bar = new Border { Width = bars[i].W, Height = 14, CornerRadius = new CornerRadius(4), Background = PUi.Br("#9FD0AA"), BorderBrush = PUi.Br("#5FA872"), BorderThickness = new Thickness(1) }; Canvas.SetLeft(bar, bars[i].X + 30); Canvas.SetTop(bar, y); c.Children.Add(bar);
            if (i < bars.Length - 1)
            {
                var link = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse($"M{bars[i].X + 30 + bars[i].W},{y + 7} h8 v21 h-14"), Stroke = PUi.Br("#5FA872"), StrokeThickness = 1.2 }; c.Children.Add(link);
            }
        }
        void Person(double x, double y, string initials, string color)
        {
            var card = new Border { Width = 112, Height = 40, CornerRadius = new CornerRadius(10), Background = Brushes.White, BorderBrush = PUi.Line, BorderThickness = new Thickness(1), BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 4, Blur = 14, Color = Color.FromArgb(34, 20, 60, 40) }) };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(8, 0), VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = PUi.Br(color), Child = new TextBlock { Text = initials, FontSize = 10, Foreground = Brushes.White, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            row.Children.Add(new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { new Border { Width = 54, Height = 5, CornerRadius = new CornerRadius(3), Background = PUi.Br("#CBD5CB") }, new Border { Width = 34, Height = 5, CornerRadius = new CornerRadius(3), Background = PUi.Br("#E2E8E2") } } });
            card.Child = row; Canvas.SetLeft(card, x); Canvas.SetTop(card, y); c.Children.Add(card);
        }
        Person(0, 78, "MB", "#1F6FD6"); Person(358, 8, "LV", "#C2410C"); Person(352, 150, "AR", "#7C3AED");
        return c;
    }

    private static string Ago(DateTime t)
    {
        var d = DateTime.Now - t;
        if (d.TotalMinutes < 1) return Loc.T("prj.wiz.ago.now");
        if (d.TotalMinutes < 60) return Loc.T("prj.wiz.ago.min", (int)d.TotalMinutes);
        if (d.TotalHours < 24) return Loc.T("prj.wiz.ago.hour", (int)d.TotalHours);
        if (d.TotalDays < 2) return Loc.T("prj.wiz.ago.yesterday");
        if (d.TotalDays < 14) return Loc.T("prj.wiz.ago.days", (int)d.TotalDays);
        return t.ToString("d");
    }

    private Control Recent()
    {
        const string W = "2.2*,1.2*,1.2*,2.2*";
        var table = new StackPanel();
        Control Head(params string[] cols)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(W), Height = 40 };
            for (var i = 0; i < cols.Length; i++) { var t = new TextBlock { Text = cols[i], FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(i == 0 ? 18 : 6, 0) }; Grid.SetColumn(t, i); g.Children.Add(t); }
            return new Border { Background = PUi.HeaderBg, Child = g, CornerRadius = new CornerRadius(12, 12, 0, 0), BorderBrush = PUi.Line, BorderThickness = new Thickness(0, 0, 0, 1) };
        }
        table.Children.Add(Head(Loc.T("prj.wiz.col.name"), Loc.T("prj.wiz.col.opened"), Loc.T("prj.wiz.col.type"), Loc.T("prj.wiz.col.status")));
        var shown = 0;
        foreach (var path in OfficeRecents.Items.Where(p => string.Equals(System.IO.Path.GetExtension(p), ProjectFile.Extension, StringComparison.OrdinalIgnoreCase) && File.Exists(p)).Take(5))
        {
            ProjectPlan plan;
            try { plan = ProjectFile.Load(path); plan.Schedule(); } catch { continue; }
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(W), Height = 52 };
            void Put(Control c, int col) { c.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(c, col); g.Children.Add(c); }
            Put(new TextBlock { Text = plan.Name, FontSize = 13.5, Foreground = PUi.Ink, Margin = new Thickness(18, 0, 6, 0), TextTrimming = TextTrimming.CharacterEllipsis }, 0);
            Put(new TextBlock { Text = Ago(File.GetLastWriteTime(path)), FontSize = 13, Foreground = PUi.Muted, Margin = new Thickness(6, 0) }, 1);
            Put(new TextBlock { Text = plan.Kind is { } k && Tags.ContainsKey(k) ? Loc.T("prj.wiz.type." + k) : "–", FontSize = 13, Foreground = PUi.Ink, Margin = new Thickness(6, 0) }, 2);
            var status = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(6, 0) };
            var faces = new StackPanel { Orientation = Orientation.Horizontal, Spacing = -8 };
            foreach (var r in plan.Resources.Take(3))
                faces.Children.Add(new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = PUi.Avatar(r.Id), BorderBrush = Brushes.White, BorderThickness = new Thickness(2), Child = new TextBlock { Text = r.Initials, FontSize = 9.5, Foreground = Brushes.White, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            status.Children.Add(faces);
            var pct = Math.Round(plan.Progress);
            var track = new Border { Width = 70, Height = 7, CornerRadius = new CornerRadius(4), Background = PUi.Br("#E5EAE5"), VerticalAlignment = VerticalAlignment.Center, Child = new Border { Width = 70 * pct / 100, Height = 7, CornerRadius = new CornerRadius(4), Background = PUi.Accent, HorizontalAlignment = HorizontalAlignment.Left } };
            status.Children.Add(track);
            status.Children.Add(new TextBlock { Text = pct + "%", FontSize = 12.5, Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center });
            Put(status, 3);
            var row = new Border { Child = g, BorderBrush = PUi.Line, BorderThickness = new Thickness(0, 0, 0, 1), Background = Brushes.Transparent, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
            var p = path;
            row.PointerEntered += (_, _) => row.Background = PUi.Br("#F4F8F4");
            row.PointerExited += (_, _) => row.Background = Brushes.Transparent;
            row.PointerPressed += (_, _) => ProjectActions.OpenInApp?.Invoke(p);
            table.Children.Add(row);
            shown++;
        }
        if (shown == 0) table.Children.Add(new TextBlock { Text = Loc.T("prj.wiz.noRecent"), Foreground = PUi.Muted, FontSize = 13, Margin = new Thickness(18, 18) });
        return new Border { Background = Brushes.White, BorderBrush = PUi.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Child = table, ClipToBounds = true };
    }

    private Control SideButton(string textKey, string icon, Action act, bool arrow)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        row.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(icon), Stroke = PUi.Br("#475569"), StrokeThickness = 1.5, Width = 18, Height = 18, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center });
        var t = new TextBlock { Text = Loc.T(textKey), FontSize = 13.5, Foreground = PUi.Ink, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; Grid.SetColumn(t, 1); row.Children.Add(t);
        if (arrow) { var a = new TextBlock { Text = "→", FontSize = 16, Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(a, 2); row.Children.Add(a); }
        var b = new Button { Content = row, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(16, 12), Background = Brushes.White, BorderBrush = PUi.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) };
        b.Click += (_, _) => act();
        return b;
    }

    private void ShowTypes()
    {
        var page = new StackPanel();

        // testata
        var hero = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 284, Margin = new Thickness(0) };
        var text = new StackPanel { Spacing = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(56, 40, 20, 30), MaxWidth = 640 };
        text.Children.Add(new TextBlock { Text = Loc.T("prj.wiz.title"), FontSize = 36, FontWeight = FontWeight.SemiBold, Foreground = PUi.Ink });
        text.Children.Add(new TextBlock { Text = Loc.T("prj.wiz.subtitle"), FontSize = 15, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap });
        hero.Children.Add(Backdrop());
        hero.Children.Add(text);
        var art = Hero(); art.Margin = new Thickness(0, 16, 30, 0); art.VerticalAlignment = VerticalAlignment.Top; Grid.SetColumn(art, 1); hero.Children.Add(art);
        page.Children.Add(new Border
        {
            Child = hero,
            Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#E3F0E5"), 0), new GradientStop(Color.Parse("#F1F7F2"), 0.55), new GradientStop(Colors.White, 1) } },
        });

        // schede
        var wrap = new WrapPanel { Margin = new Thickness(56, 0, 56, 0), MaxWidth = 1160, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var c in Cards) wrap.Children.Add(KindCard(c));
        wrap.Margin = new Thickness(56, -8, 0, 0); wrap.Width = 1016;
        page.Children.Add(wrap);

        // recenti + azioni
        var lower = new Grid { ColumnDefinitions = new ColumnDefinitions("*,270"), ColumnSpacing = 24, Margin = new Thickness(56, 10, 56, 40), Width = 998, HorizontalAlignment = HorizontalAlignment.Left };
        var left = new StackPanel { Spacing = 12 };
        left.Children.Add(new TextBlock { Text = Loc.T("prj.wiz.recent"), FontSize = 18, FontWeight = FontWeight.SemiBold, Foreground = PUi.Ink });
        left.Children.Add(Recent());
        lower.Children.Add(left);
        var right = new StackPanel { Spacing = 12, Margin = new Thickness(0, 36, 0, 0) };
        right.Children.Add(SideButton("prj.wiz.browse", "M4 6h16 M4 12h16 M4 18h16", () => ProjectActions.BrowseTemplates?.Invoke(), true));
        right.Children.Add(SideButton("prj.wiz.import", "M12 3v12 M7 10l5 5 5-5 M5 21h14", async () => { var r = await ProjectImport.RunAsync(this); if (r is { } x) _importNote.Text = x.Message; }, false));
        (_importNote.Parent as Panel)?.Children.Remove(_importNote);   // coming back from the details step shows this page again
        right.Children.Add(_importNote);
        Grid.SetColumn(right, 1); lower.Children.Add(right);
        page.Children.Add(lower);
        SetBody(new ScrollViewer { Content = page, Background = Brushes.White });
    }

    private readonly TextBlock _importNote = new() { FontSize = 12, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap };

    private void ShowDetails()
    {
        var name = new TextBox { Text = Loc.T("prj.wiz.type." + _kind) is var t && _kind != "blank" ? t : Loc.T("prj.defaultName") };
        var start = new CalendarDatePicker { SelectedDate = NextMonday(), HorizontalAlignment = HorizontalAlignment.Stretch };
        var currency = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var c in Currencies.All) currency.Items.Add($"{c.Symbol}  {c.Code} – {c.Name}");
        currency.SelectedIndex = 0;
        NumericUpDown Num() => new() { Minimum = 0, Maximum = 1_000_000_000, Increment = 100, FormatString = "0.##", Value = 0 };
        var budget = Num(); var revenue = Num();
        var holidays = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        holidays.Items.Add(Loc.T("prj.wiz.noHolidays"));
        foreach (var c in HolidayCatalog.Countries) holidays.Items.Add(HolidayCatalog.CountryName(c) + " (" + c + ")");
        holidays.SelectedIndex = HolidayCatalog.GuessCountry() is { } g ? HolidayCatalog.Countries.ToList().IndexOf(g) + 1 : 0;
        var error = new TextBlock { Foreground = PUi.Crit, FontSize = 12, IsVisible = false };

        static Control F(string key, Control c) { var s = new StackPanel { Spacing = 3 }; s.Children.Add(new TextBlock { Text = Loc.T(key), FontSize = 12, Foreground = PUi.Muted }); s.Children.Add(c); return s; }

        var form = new StackPanel { Spacing = 12, Width = 460 };
        form.Children.Add(F("prj.wiz.name", name));
        form.Children.Add(F("prj.wiz.start", start));
        form.Children.Add(F("prj.costs.currency", currency));
        form.Children.Add(F("prj.costs.budgetField", budget));
        form.Children.Add(F("prj.costs.revenueField", revenue));
        form.Children.Add(F("prj.wiz.holidays", holidays));
        form.Children.Add(new TextBlock { Text = Loc.T("prj.wiz.holidaysHelp"), FontSize = 11.5, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap });
        form.Children.Add(new TextBlock { Text = Loc.T("prj.wiz.later"), FontSize = 12, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap });
        form.Children.Add(error);

        var back = new Button { Content = Loc.T("prj.wiz.back"), Padding = new Thickness(16, 8), MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
        var create = new Button { Content = Loc.T("prj.wiz.create"), Padding = new Thickness(16, 8), MinWidth = 140, Background = PUi.Accent, Foreground = Brushes.White, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = true };
        back.Click += (_, _) => ShowTypes();
        create.Click += (_, _) =>
        {
            var n = name.Text?.Trim() ?? "";
            if (n.Length == 0) { error.Text = Loc.T("prj.edit.errName"); error.IsVisible = true; return; }
            Created?.Invoke(new NewProjectOptions(_kind, n, (start.SelectedDate ?? DateTime.Today).Date, Currencies.All[Math.Max(0, currency.SelectedIndex)].Code, (double)(budget.Value ?? 0), (double)(revenue.Value ?? 0), holidays.SelectedIndex > 0 ? HolidayCatalog.Countries[holidays.SelectedIndex - 1] : null));
        };
        form.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0), Children = { back, create } });

        var card = new Border { Background = PUi.Bg, BorderBrush = PUi.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(28), Child = form, HorizontalAlignment = HorizontalAlignment.Center };
        var page = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        page.Children.Add(Title("prj.wiz.type." + _kind, "prj.wiz.details"));
        page.Children.Add(card);
        SetBody(new ScrollViewer { Content = page });
    }

    private static DateTime NextMonday()
    {
        var d = DateTime.Today;
        var ahead = ((int)DayOfWeek.Monday - (int)d.DayOfWeek + 7) % 7;
        return d.AddDays(ahead == 0 ? 7 : ahead);
    }
}
