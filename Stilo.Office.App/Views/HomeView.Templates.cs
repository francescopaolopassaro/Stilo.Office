using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views;

/// <summary>Home: barra delle categorie, ricerca e griglia dei modelli con miniature disegnate.</summary>
public partial class HomeView
{
    private sealed record Tpl(string Id, string Cat, OfficeModule Module, bool Recommended);

    private static readonly Tpl[] Templates =
    [
        new("blank", "docs", OfficeModule.Writer, true), new("letter", "docs", OfficeModule.Writer, true), new("cv", "docs", OfficeModule.Writer, true),
        new("report", "reports", OfficeModule.Writer, true), new("deck", "slides", OfficeModule.Presentations, true),
        new("invoice", "sheets", OfficeModule.Calc, true), new("budget", "sheets", OfficeModule.Calc, true), new("pdf", "pdf", OfficeModule.Pdf, true),
        new("sales", "reports", OfficeModule.Calc, true), new("orgchart", "diagrams", OfficeModule.Diagrams, true), new("loan", "sheets", OfficeModule.Calc, false),
        new("deckblank", "slides", OfficeModule.Presentations, false), new("sheetblank", "sheets", OfficeModule.Calc, false),
        new("diagblank", "diagrams", OfficeModule.Diagrams, false), new("imageblank", "images", OfficeModule.Images, false),
        new("pivotsales", "sheets", OfficeModule.Calc, true), new("kpi", "reports", OfficeModule.Calc, true), new("inventory", "sheets", OfficeModule.Calc, false), new("tasks", "sheets", OfficeModule.Calc, false),
        new("projectdemo", "project", OfficeModule.Project, true), new("projectblank", "project", OfficeModule.Project, false),
    ];

    private static readonly (string id, string icon)[] Cats =
    [
        ("rec", "M12 3l2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17l-5.4 2.9 1-6.1L3.2 9.5l6.1-.9z"),
        ("docs", "M6 3h8l5 5v13H6z M14 3v5h5 M9 13h7 M9 17h7"),
        ("sheets", "M4 4h16v16H4z M4 10h16 M4 15h16 M10 4v16"),
        ("slides", "M12 12 12 3a9 9 0 1 1-9 9z M12 3a9 9 0 0 1 9 9h-9z"),
        ("pdf", "M6 3h8l5 5v13H6z M14 3v5h5 M9 16h6"),
        ("reports", "M5 20V12 M10 20V7 M15 20v-6 M20 20V4"),
        ("diagrams", "M6 6a2 2 0 100 .01 M18 6a2 2 0 100 .01 M12 19a2 2 0 100 .01 M8 6.5l3 11 M16 6.5l-3 11 M8 6h8"),
        ("images", "M4 5h16v14H4z M4 16l5-5 4 4 3-3 4 4 M15.5 9.5a1.2 1.2 0 100 .01"),
        ("project", "M3 5h18 M3 12h18 M3 19h18 M5 3v4 M5 10v4 M5 17v4"),
    ];

    private string _cat = "rec";

    private void InitTemplates()
    {
        SearchBox.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) BuildTemplates(); };
        SearchBox.Watermark = Loc.T("home.tpl.search");
        Loc.Instance.Changed += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { SearchBox.Watermark = Loc.T("home.tpl.search"); BuildTabs(); BuildTemplates(); });
        // la rotella scorre la barra delle categorie in orizzontale
        TabsScroll.PointerWheelChanged += (_, e) =>
        {
            var d = Math.Abs(e.Delta.Y) > Math.Abs(e.Delta.X) ? e.Delta.Y : -e.Delta.X;
            TabsScroll.Offset = TabsScroll.Offset.WithX(Math.Max(0, TabsScroll.Offset.X - d * 60));
            e.Handled = true;
        };
        TabsLeft.Click += (_, _) => TabsScroll.Offset = TabsScroll.Offset.WithX(Math.Max(0, TabsScroll.Offset.X - 260));
        TabsRight.Click += (_, _) => TabsScroll.Offset = TabsScroll.Offset.WithX(Math.Min(TabsScroll.Extent.Width - TabsScroll.Viewport.Width, TabsScroll.Offset.X + 260));
        TabsScroll.ScrollChanged += (_, _) =>
        {
            var overflow = TabsScroll.Extent.Width > TabsScroll.Viewport.Width + 1;
            TabsLeft.IsVisible = TabsRight.IsVisible = overflow;
            TabsLeft.IsEnabled = TabsScroll.Offset.X > 1;
            TabsRight.IsEnabled = TabsScroll.Offset.X < TabsScroll.Extent.Width - TabsScroll.Viewport.Width - 1;
        };
        BuildTabs(); BuildTemplates();
    }

    private void BuildTabs()
    {
        TabsPanel.Children.Clear();
        foreach (var (id, icon) in Cats)
        {
            var selected = id == _cat; var cid = id;
            var ink = selected ? "#6B4A12" : "#4A3F2B";
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new Path { Data = Geometry.Parse(icon), Width = 18, Height = 18, Stretch = Stretch.Uniform, Stroke = new SolidColorBrush(Color.Parse(selected ? "#7A5A18" : "#9C7434")), StrokeThickness = 1.5, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Fill = selected ? new SolidColorBrush(Color.Parse("#7A5A18")) : null });
            row.Children.Add(new TextBlock { Text = Loc.T("home.tpl.cat." + id), FontSize = 14, FontWeight = selected ? FontWeight.SemiBold : FontWeight.Normal, Foreground = new SolidColorBrush(Color.Parse(ink)), VerticalAlignment = VerticalAlignment.Center });
            var b = new Button
            {
                Content = row, Height = 40, Padding = new Thickness(18, 0), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand), CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(0),
                Background = selected ? new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#E9C56F"), 0), new GradientStop(Color.Parse("#C9A04A"), 1) } } : Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            b.Classes.Add("tab");
            b.Click += (_, _) => { _cat = cid; BuildTabs(); BuildTemplates(); };
            TabsPanel.Children.Add(b);
            if (selected) Avalonia.Threading.Dispatcher.UIThread.Post(() => b.BringIntoView(), Avalonia.Threading.DispatcherPriority.Loaded);
        }
    }

    private void BuildTemplates()
    {
        TplPanel.Children.Clear();
        var q = (SearchBox.Text ?? "").Trim();
        var list = Templates.Where(t => _cat == "rec" ? t.Recommended : t.Cat == _cat).ToList();
        if (q.Length > 0) list = Templates.Where(t => Loc.T("home.tpl." + t.Id).Contains(q, StringComparison.CurrentCultureIgnoreCase) || Loc.T("home.tpl." + t.Id + ".sub").Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
        var first = true;
        foreach (var t in list)
        {
            var tpl = t;
            var thumb = new Border { Height = 112, ClipToBounds = true, CornerRadius = new CornerRadius(11, 11, 0, 0), Child = Thumb(t.Id) };
            var text = new StackPanel { Spacing = 1, Margin = new Thickness(14, 9, 10, 10) };
            text.Children.Add(new TextBlock { Text = Loc.T("home.tpl." + t.Id), FontSize = 14.5, FontWeight = FontWeight.Medium, Foreground = new SolidColorBrush(Color.Parse("#2A2418")), TextTrimming = TextTrimming.CharacterEllipsis });
            text.Children.Add(new TextBlock { Text = Loc.T("home.tpl." + t.Id + ".sub"), FontSize = 12.5, Foreground = new SolidColorBrush(Color.Parse("#6F6552")), TextTrimming = TextTrimming.CharacterEllipsis });
            var bottom = new Border { Background = new SolidColorBrush(Color.Parse("#FBF6E9")), BorderBrush = new SolidColorBrush(Color.Parse("#E7D6AC")), BorderThickness = new Thickness(0, 1, 0, 0), Child = text, CornerRadius = new CornerRadius(0, 0, 11, 11) };
            var stack = new StackPanel(); stack.Children.Add(thumb); stack.Children.Add(bottom);
            var highlight = first && _cat == "rec" && q.Length == 0; first = false;
            var card = new Button
            {
                Width = 214, Margin = new Thickness(0, 0, 14, 14), Padding = new Thickness(0), Content = stack, HorizontalContentAlignment = HorizontalAlignment.Stretch, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                BorderThickness = new Thickness(highlight ? 2 : 1), BorderBrush = new SolidColorBrush(Color.Parse(highlight ? "#D2A24E" : "#E3CFA0")), CornerRadius = new CornerRadius(12), ClipToBounds = true,
                Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#F6EBD0"), 0), new GradientStop(Color.Parse("#F1E3C0"), 1) } },
            };
            card.Classes.Add("tplcard");
            card.Click += (_, _) => OpenTemplate(tpl);
            TplPanel.Children.Add(card);
        }
        if (list.Count == 0) TplPanel.Children.Add(new TextBlock { Text = Loc.T("home.tpl.none"), Foreground = new SolidColorBrush(Color.Parse("#7A7060")), Margin = new Thickness(6, 20) });
    }

    private void OpenTemplate(Tpl t)
    {
        if (t.Module == OfficeModule.Images && TopLevel.GetTopLevel(this) is MainWindow mw) { mw.RequestNewImage(); return; }
        if (t.Id == "projectdemo") { OfficeShellState.Instance.NewSession(OfficeModule.Project, null, Loc.T("prj.demo.name"), Stilo.Office.Project.SampleProject.Create(Loc.T("prj.demo.name"))); return; }
        if (!Stilo.Office.Blazor.Documents.TemplateFactory.Open(t.Id)) OfficeShellState.Instance.NewSession(t.Module);
    }

    // ── Miniature ───────────────────────────────────────────────

    private static IBrush B(string c) => new SolidColorBrush(Color.Parse(c));

    private static Border R(double x, double y, double w, double h, string fill, double r = 0, string? stroke = null)
    {
        var b = new Border { Width = w, Height = h, Background = B(fill), CornerRadius = new CornerRadius(r) };
        if (stroke is not null) { b.BorderBrush = B(stroke); b.BorderThickness = new Thickness(1); }
        Canvas.SetLeft(b, x); Canvas.SetTop(b, y); return b;
    }

    private static void Bars(Canvas c, double x, double y, double w, int n, double gap = 5, string col = "#C9CCD2", double h = 2.2)
    {
        for (var i = 0; i < n; i++) c.Children.Add(R(x, y + i * gap, i == n - 1 ? w * 0.62 : w, h, col, 1));
    }

    private static Path P(string data, string? fill, string? stroke = null, double th = 1, double x = 0, double y = 0)
    {
        var p = new Path { Data = Geometry.Parse(data), Fill = fill is null ? null : B(fill), Stroke = stroke is null ? null : B(stroke), StrokeThickness = th };
        Canvas.SetLeft(p, x); Canvas.SetTop(p, y); return p;
    }

    private static Border Page(Canvas c, double x, double y, double w, double h)
    {
        var b = new Border { Width = w, Height = h, Background = Brushes.White, BoxShadow = BoxShadows.Parse("0 2 8 0 #33000000"), BorderBrush = B("#E8E4DA"), BorderThickness = new Thickness(1) };
        Canvas.SetLeft(b, x); Canvas.SetTop(b, y); c.Children.Add(b); return b;
    }

    private static Control Thumb(string id)
    {
        var c = new Canvas { Width = 214, Height = 112 };
        switch (id)
        {
            case "blank":
                Page(c, 57, 11, 100, 110); c.Children.Add(P("M0 0 L18 0 L18 18 Z", "#EFEAE0", "#DDD6C6", 1, 139, 11)); break;
            case "letter":
                Page(c, 66, 11, 82, 110); c.Children.Add(R(72, 18, 22, 2.4, "#333")); c.Children.Add(R(118, 17, 24, 5, "#9C7434", 1));
                c.Children.Add(R(72, 28, 30, 2, "#C9A04A")); Bars(c, 72, 38, 70, 10, 5.4); break;
            case "cv":
                Page(c, 62, 11, 90, 110); c.Children.Add(R(62, 11, 90, 22, "#1F2A44")); c.Children.Add(R(62, 33, 90, 2, "#C9A04A"));
                c.Children.Add(R(68, 17, 44, 4, "#FFFFFF", 1)); c.Children.Add(R(68, 24, 30, 2.2, "#E3C06B", 1));
                c.Children.Add(R(62, 35, 30, 86, "#F6F1E4")); Bars(c, 67, 42, 20, 3, 5, "#C9A04A", 2); c.Children.Add(R(67, 60, 18, 2.4, "#9C7434"));
                for (var k = 0; k < 4; k++) { c.Children.Add(R(67, 68 + k * 7, 20, 2, "#CFC6B0", 1)); c.Children.Add(R(67, 71 + k * 7, 12 + (k % 2) * 4, 1.6, "#C9A04A", 1)); }
                c.Children.Add(R(98, 41, 28, 3, "#1F2A44")); Bars(c, 98, 48, 48, 3, 5, "#B9BCC3"); c.Children.Add(R(98, 68, 34, 3, "#1F2A44")); Bars(c, 98, 75, 48, 5, 5, "#B9BCC3"); break;
            case "invoice":
                Page(c, 40, 11, 134, 110); c.Children.Add(new TextBlock { Text = "INVOICE", FontSize = 11, FontWeight = FontWeight.Bold, Foreground = B("#1F2A44"), [Canvas.LeftProperty] = 48.0, [Canvas.TopProperty] = 15.0 });
                c.Children.Add(R(130, 18, 36, 3, "#9C7434", 1)); c.Children.Add(R(40, 34, 134, 2, "#C9A04A")); c.Children.Add(R(48, 40, 56, 2.2, "#B9BCC3", 1)); c.Children.Add(R(130, 40, 36, 2.2, "#B9BCC3", 1));
                c.Children.Add(R(48, 50, 118, 8, "#1F2A44"));
                for (var k = 0; k < 4; k++) { c.Children.Add(R(50, 63 + k * 8, 62, 2, "#C9CCD2", 1)); c.Children.Add(R(144, 63 + k * 8, 20, 2, "#C9CCD2", 1)); c.Children.Add(R(48, 67 + k * 8, 118, 0.8, "#E7DFC9")); }
                c.Children.Add(R(112, 98, 54, 12, "#F6F1E4")); c.Children.Add(R(112, 98, 54, 1.6, "#C9A04A")); c.Children.Add(R(140, 103, 22, 3, "#1F2A44", 1)); break;
            case "orgchart":
                Page(c, 22, 12, 170, 108);
                c.Children.Add(R(88, 18, 38, 14, "#1F2A44", 3)); c.Children.Add(P("M107 32 V42 M47 42 H167 M47 42 V50 M87 42 V50 M127 42 V50 M167 42 V50", null, "#C9A04A", 1.3));
                foreach (var x in new[] { 30.0, 70.0, 110.0, 150.0 }) c.Children.Add(R(x, 50, 34, 13, "#FBF6E9", 3, "#C9A04A"));
                c.Children.Add(P("M47 63 V72 M20 72 H114 M37 72 V80 M71 72 V80 M105 72 V80", null, "#C9A04A", 1.1));
                foreach (var x in new[] { 22.0, 56.0, 90.0 }) c.Children.Add(R(x, 80, 30, 12, "#FFFFFF", 3, "#B9BCC3"));
                c.Children.Add(R(130, 80, 56, 12, "#FFFFFF", 3, "#B9BCC3")); c.Children.Add(P("M167 63 V72 M158 72 H158 V80", null, "#C9A04A", 1.1)); break;
            case "loan":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(32, 20, 58, 3, "#333", 1)); c.Children.Add(R(32, 30, 40, 14, "#F4F8FD", 2, "#C5D6EE")); c.Children.Add(R(32, 48, 40, 14, "#F4F8FD", 2, "#C5D6EE"));
                c.Children.Add(R(100, 22, 80, 22, "#F6F1E4", 3)); c.Children.Add(new TextBlock { Text = "$1,458", FontSize = 11, FontWeight = FontWeight.Bold, Foreground = B("#9C7434"), [Canvas.LeftProperty] = 118.0, [Canvas.TopProperty] = 26.0 });
                c.Children.Add(P("M32 108 L32 76 C70 78 110 92 180 106 L180 108 Z", "#BFD6F2", "#3F7FC8", 1.4)); break;
            case "report":
                Page(c, 52, 12, 110, 108);
                c.Children.Add(new Border { Width = 110, Height = 56, ClipToBounds = true, Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#F7F1E3"), 0), new GradientStop(Color.Parse("#B6C2D2"), 1) }, }, [Canvas.LeftProperty] = 52.0, [Canvas.TopProperty] = 12.0 });
                c.Children.Add(P("M60 68 V44 L68 40 V68 Z M72 68 V30 L80 26 V68 Z M84 68 V38 L94 34 V68 Z M98 68 V24 L108 18 V68 Z M112 68 V40 L122 36 V68 Z M126 68 V32 L136 30 V68 Z", "#6C84A6"));
                c.Children.Add(P("M52 62 C80 40 120 60 162 40 V68 H52 Z", "#C9A04A")); c.Children.Add(R(52, 12, 12, 56, "#9C7434"));
                c.Children.Add(R(70, 26, 60, 4, "#7A5A18", 1)); c.Children.Add(R(70, 34, 40, 3, "#C9A04A", 1)); Bars(c, 62, 78, 90, 5, 5.5); break;
            case "deck": case "deckblank":
                c.Children.Add(new Border { Width = 150, Height = 84, Background = Brushes.White, BoxShadow = BoxShadows.Parse("0 2 8 0 #33000000"), [Canvas.LeftProperty] = 32.0, [Canvas.TopProperty] = 14.0 });
                c.Children.Add(R(32, 14, 14, 84, "#B58B3C")); c.Children.Add(P("M46 98 C80 60 120 90 182 40 V98 Z", "#F1DEAA")); c.Children.Add(P("M46 98 C90 70 130 96 182 60 V98 Z", "#E6C57A"));
                c.Children.Add(R(58, 26, 70, 4, "#9C7434", 1)); Bars(c, 58, 38, 90, 3, 6, "#B9BCC3"); break;
            case "sheetblank":
                Page(c, 14, 14, 186, 108); c.Children.Add(R(14, 14, 186, 7, "#3C9A6B")); 
                for (var r = 0; r < 12; r++) c.Children.Add(R(14, 26 + r * 8, 186, 1, "#CFE3D6"));
                for (var k = 0; k < 6; k++) c.Children.Add(R(34 + k * 28, 21, 1, 100, "#CFE3D6"));
                for (var k = 0; k < 6; k++) c.Children.Add(R(18 + k * 28, 15.5, 18, 3, "#BEE0CC", 1)); break;
            case "budget":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(32, 20, 50, 3, "#333", 1)); Bars(c, 32, 28, 50, 3, 5);
                for (var k = 0; k < 6; k++) c.Children.Add(R(34 + k * 9, 76 - (k + 1) * 5 - k, 6, (k + 1) * 5 + k, k % 2 == 0 ? "#3F7FC8" : "#5C9BE0"));
                c.Children.Add(P("M148 40 L148 22 A18 18 0 0 1 164 46 Z", "#3F7FC8")); c.Children.Add(P("M148 40 L164 46 A18 18 0 0 1 134 54 Z", "#E8B23C")); c.Children.Add(P("M148 40 L134 54 A18 18 0 0 1 148 22 Z", "#7DB4EA")); break;
            case "pdf":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(32, 20, 34, 14, "#C8472F", 2)); c.Children.Add(new TextBlock { Text = "PDF", FontSize = 8.5, FontWeight = FontWeight.Bold, Foreground = Brushes.White, [Canvas.LeftProperty] = 38.0, [Canvas.TopProperty] = 22.0 });
                Bars(c, 32, 44, 60, 5, 6); Bars(c, 104, 22, 76, 9, 5.5); c.Children.Add(P("M110 120 C140 80 170 100 192 70 V120 Z", "#F2D8C8")); c.Children.Add(P("M130 120 C160 96 180 112 192 96 V120 Z", "#C8472F")); break;
            case "sales":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(32, 20, 54, 3, "#333", 1));
                for (var k = 0; k < 9; k++) c.Children.Add(R(34 + k * 8.5, 74 - 8 - k * 3.6, 6, 8 + k * 3.6, "#3F7FC8"));
                c.Children.Add(P("M110 56 L124 46 L136 52 L150 36 L164 40 L180 24", null, "#2B64B8", 1.6)); Bars(c, 104, 70, 76, 4, 5.4); Bars(c, 32, 84, 60, 3, 5.4); break;
            case "pivotsales":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(32, 20, 60, 3, "#333", 1));
                c.Children.Add(R(32, 30, 56, 8, "#1A73E8", 1)); for (var k = 0; k < 5; k++) c.Children.Add(R(32, 38 + k * 8, 56, 8, k % 2 == 0 ? "#FFFFFF" : "#E8F0FE", 0, "#A8C7FA"));
                c.Children.Add(R(98, 30, 84, 8, "#E67E22", 1)); for (var k = 0; k < 4; k++) c.Children.Add(R(98, 38 + k * 8, 84, 8, k % 2 == 0 ? "#FFFFFF" : "#FDF0E3", 0, "#F1B985"));
                c.Children.Add(R(98, 70, 84, 8, "#F8D5B0", 0)); for (var k = 0; k < 4; k++) c.Children.Add(R(104 + k * 18, 106 - (k + 2) * 6, 10, (k + 2) * 6, "#2E9E5B")); break;
            case "kpi":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(32, 20, 54, 3, "#333", 1));
                for (var k = 0; k < 7; k++) c.Children.Add(R(36 + k * 20, 100 - (14 + k * 6), 12, 14 + k * 6, "#16A0B3"));
                c.Children.Add(P("M40 78 L58 70 L76 74 L96 60 L116 56 L136 44 L156 34", null, "#E67E22", 1.8)); c.Children.Add(P("M36 90 L170 36", null, "#8E44AD", 1.2)); break;
            case "inventory":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(32, 20, 148, 8, "#E67E22", 1));
                for (var k = 0; k < 8; k++) { c.Children.Add(R(32, 28 + k * 8, 148, 8, k % 2 == 1 ? "#FDF0E3" : "#FFFFFF", 0, "#F1B985")); c.Children.Add(R(140, 30 + k * 8, 30, 4, k == 2 || k == 5 ? "#C0392B" : "#2E9E5B", 2)); }
                break;
            case "tasks":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(32, 20, 90, 8, "#2B2F36", 1));
                for (var k = 0; k < 8; k++) { c.Children.Add(R(32, 28 + k * 8, 90, 8, k % 2 == 1 ? "#ECEEF1" : "#FFFFFF", 0, "#B0B5BE")); c.Children.Add(R(36, 30 + k * 8, 4, 4, k < 3 ? "#2E9E5B" : "#FFFFFF", 2, "#9AA0A6")); }
                c.Children.Add(P("M152 60 L152 36 A24 24 0 0 1 174 70 Z", "#1A73E8")); c.Children.Add(P("M152 60 L174 70 A24 24 0 0 1 134 80 Z", "#E67E22")); c.Children.Add(P("M152 60 L134 80 A24 24 0 0 1 152 36 Z", "#2E9E5B")); break;
            case "diagblank":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(84, 22, 46, 20, "#EEE6FB", 3, "#8E5DD6")); c.Children.Add(R(50, 70, 46, 20, "#EEE6FB", 3, "#8E5DD6")); c.Children.Add(R(118, 70, 46, 20, "#EEE6FB", 3, "#8E5DD6"));
                c.Children.Add(P("M107 42 V56 M73 70 V56 H141 V70", null, "#8E5DD6", 1.3)); break;
            case "projectdemo":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(22, 12, 170, 12, "#2F7D3E", 0)); c.Children.Add(R(30, 32, 40, 6, "#2F7D3E", 3)); c.Children.Add(R(60, 44, 54, 6, "#1F6FD6", 3)); c.Children.Add(R(100, 56, 44, 6, "#1F6FD6", 3)); c.Children.Add(R(130, 68, 50, 6, "#C0392B", 3)); c.Children.Add(R(60, 80, 36, 6, "#9DB8E8", 3));
                c.Children.Add(P("M70 38 V47 M114 50 V59 M144 62 V71", null, "#7A7A7A", 1)); break;
            case "projectblank":
                Page(c, 22, 12, 170, 108); c.Children.Add(R(22, 12, 170, 12, "#2F7D3E", 0)); for (var k = 0; k < 5; k++) { c.Children.Add(R(30, 34 + k * 14, 150, 1, "#DADFDA")); c.Children.Add(new Ellipse { Width = 7, Height = 7, Stroke = B("#9AA39A"), StrokeThickness = 1, [Canvas.LeftProperty] = 32.0, [Canvas.TopProperty] = 36.0 + k * 14 }); }
                break;
            case "imageblank":
                Page(c, 40, 14, 134, 98); c.Children.Add(R(46, 20, 122, 86, "#EAF2FB")); c.Children.Add(new Ellipse { Width = 14, Height = 14, Fill = B("#E8B23C"), [Canvas.LeftProperty] = 138.0, [Canvas.TopProperty] = 28.0 });
                c.Children.Add(P("M46 106 L82 62 L104 86 L124 70 L168 106 Z", "#7DA0C8")); c.Children.Add(P("M46 106 L70 80 L92 106 Z", "#4F7FB0")); break;
        }
        return c;
    }
}
