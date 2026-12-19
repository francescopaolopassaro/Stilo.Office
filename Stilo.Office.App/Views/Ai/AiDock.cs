using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Styling;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Stilo.Office.App.Mcp;
using Stilo.Office.Core;
using Stilo.Office.Core.Ai;

namespace Stilo.Office.App.Views.Ai;

/// <summary>
/// La dock «Intelligenza Artificiale»: chat, attività pronte e scelta del modello, tutto con controlli nativi Avalonia e uno stile
/// moderno da assistente (vedi <see cref="AiTheme"/>). Il lavoro lo fa Kodinn (un programma separato, installato solo se l'utente
/// lo vuole): la dock gli parla con i suoi comandi e legge la sua uscita <c>stream-json</c>. Può stare agganciata a destra
/// della finestra o staccata in una finestra propria.
/// </summary>
public sealed class AiDock : UserControl
{
    private readonly AiSettings _settings = AiSettings.Instance;
    private readonly ContentControl _body = new();
    private string? _exe;
    private KodinnCliChat? _chat;
    private CancellationTokenSource? _run;
    private string _tab = "chat";
    private IReadOnlyList<ProviderInfo> _providers = [];
    private IReadOnlyList<ProviderPreset> _presets = [];
    private string? _providerNote;
    private string? _confirmRemove;
    private string _draft = "";
    private readonly List<string> _attachments = [];

    // La chat vive finché vive la dock: cambiare scheda non la perde.
    private readonly StackPanel _messages = new() { Spacing = 14, Margin = new Thickness(14, 10) };
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    private TextBox? _input;
    private Button? _send;
    private Control? _empty;

    /// <summary>La dock chiede di chiudersi o di staccarsi/riagganciarsi: ci pensa chi la contiene.</summary>
    public event Action? CloseRequested;
    public event Action? DetachToggled;
    public bool IsDetached { get; set; }

    public AiDock()
    {
        // Il tema dei pulsanti, al passaggio del mouse o alla pressione, sostituisce lo sfondo (il pulsante «Approva» diventava grigio): qui lo sfondo del pulsante resta il suo.
        foreach (var state in new[] { ":pointerover", ":pressed" })
            Styles.Add(new Avalonia.Styling.Style(x => x.OfType<Button>().Class(state).Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
            {
                Setters = { new Avalonia.Styling.Setter(ContentPresenter.BackgroundProperty, new Avalonia.Data.Binding("Background") { RelativeSource = new Avalonia.Data.RelativeSource(Avalonia.Data.RelativeSourceMode.TemplatedParent) }) },
            });
        _scroll.Content = _messages;
        Content = new Border { Background = AiTheme.Page, Child = _body };
        Loc.Instance.Changed += () => Dispatcher.UIThread.Post(Rebuild);
        Rebuild();
        _ = RefreshAsync();
#if DEBUG
        if (Environment.GetEnvironmentVariable("STILO_AI_DEMO") is "1" or "top") Dispatcher.UIThread.Post(Demo, DispatcherPriority.Loaded);
        // Solo per verifiche: invia una richiesta dall'interno del dock, senza tastiera né mouse.
        if (Environment.GetEnvironmentVariable("STILO_AI_AUTORUN") is { Length: > 0 } auto)
            DispatcherTimer.RunOnce(async () => { foreach (var part in auto.Split("||")) { await AskAsync(part.Trim()); await Task.Delay(1500); } }, TimeSpan.FromSeconds(3));
#endif
    }

#if DEBUG
    /// <summary>Solo per sviluppo: una conversazione di esempio per vedere le schede senza chiamare nessun modello.</summary>
    private void Demo()
    {
        if (_empty is not null) { _messages.Children.Remove(_empty); _empty = null; }
        _messages.Children.Add(AiMessages.User("Crea il mio curriculum da curriculum.txt"));
        var m = new AssistantMessage(_ => { });
        _messages.Children.Add(m);
        m.AddTool("t1", "read_file", "curriculum.txt"); m.CompleteTool("t1", true);
        if (Environment.GetEnvironmentVariable("STILO_AI_DEMO_FILE") is { Length: > 0 } demoFile && File.Exists(demoFile)) m.AppendText(File.ReadAllText(demoFile)); else m.AppendText("Ho letto il file. Ecco **il piano**:\n```plan\n{steps:[{title:\"Leggere il file\",status:\"done\"},{title:\"Scegliere il modello\",status:\"current\"},{title:\"Creare e salvare il Word\",status:\"pending\"},]}\n```\nPrima di procedere:\n```ask\n{\"question\":\"Quale modello vuoi usare per il curriculum?\",\"options\":[{\"label\":\"Curriculum Vitae (blu e oro)\",\"description\":\"Il modello di Stilo, a due colonne\"},{\"label\":\"Lettera professionale\",\"description\":\"Più sobrio, una colonna\"}]}\n```\n```review\n{\"title\":\"Profilo\",\"location\":\"Paragrafo 2\",\"confidence\":86,\"old\":\"Il report è stato scritto dal team in modo generico.\",\"new\":\"Il team ha redatto il report con metriche dettagliate e obiettivi chiari.\"}\n```");
        m.Finish("", 1820, true);
        if (Environment.GetEnvironmentVariable("STILO_AI_DEMO") == "top") Dispatcher.UIThread.Post(() => _scroll.Offset = default, DispatcherPriority.Background); else _scroll.ScrollToEnd();
    }
#endif

    // ────────────────────────────────────────────────────── struttura ──

    private void Rebuild()
    {
        // ciò che l'utente sta scrivendo si salva; lo scorrimento della chat si stacca dalla pagina vecchia prima di entrare nella nuova
        if (_input is not null) _draft = _input.Text ?? "";
        (_scroll.Parent as Panel)?.Children.Remove(_scroll);
        if (_empty is not null) _messages.Children.Remove(_empty);   // la schermata «Come posso aiutarti?» non deve restare sopra ai messaggi
        _empty = null;

        var root = new DockPanel();
        var header = Header();
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);

        if (_exe is null) { root.Children.Add(InstallPanel()); _body.Content = root; return; }

        var tabs = TabBar();
        DockPanel.SetDock(tabs, Dock.Top); root.Children.Add(tabs);
        root.Children.Add(_tab switch { "tasks" => TasksPage(), "models" => ModelsPage(), _ => ChatPage() });
        _body.Content = root;
    }

    private Control Header()
    {
        var current = _providers.FirstOrDefault(p => p.Name == _settings.Provider) ?? _providers.FirstOrDefault(p => p.IsDefault);
        var title = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Children = { new TextBlock { Text = Loc.T("ia.title"), FontWeight = FontWeight.Bold, FontSize = 15, Foreground = AiTheme.Ink }, Chip("● " + Loc.T("ia.hitl.badge"), AiTheme.Green) } },
                new TextBlock { Text = current is null ? "" : $"{current.Name} · {current.Model}", FontSize = 11, Foreground = AiTheme.Muted, TextTrimming = TextTrimming.CharacterEllipsis, IsVisible = current is not null },
            },
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center,
            Children = { IconButton(IsDetached ? "ia.attach" : "ia.detach", IsDetached ? "⇥" : "⧉", () => DetachToggled?.Invoke()), IconButton("ia.close", "✕", () => CloseRequested?.Invoke()) },
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10, Margin = new Thickness(14, 10) };
        var avatar = AiTheme.Avatar(34); avatar.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(avatar);
        Grid.SetColumn(title, 1); grid.Children.Add(title);
        Grid.SetColumn(buttons, 2); grid.Children.Add(buttons);
        return new Border { Child = grid, Background = AiTheme.Page };
    }

    /// <summary>Le tre schede come un selettore a pillola: quella attiva è una carta bianca sollevata.</summary>
    private Control TabBar()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };
        var i = 0;
        foreach (var (id, key) in new[] { ("chat", "ia.tab.chat"), ("tasks", "ia.tab.tasks"), ("models", "ia.tab.models") })
        {
            var active = _tab == id;
            var tab = new Border
            {
                Margin = new Thickness(1), Padding = new Thickness(0, 7), CornerRadius = new CornerRadius(9), Cursor = new Cursor(StandardCursorType.Hand),
                Background = active ? Brushes.White : Brushes.Transparent, BoxShadow = active ? AiTheme.Shadow(20, 6, 1) : default,
                Child = new TextBlock { Text = Loc.T(key), HorizontalAlignment = HorizontalAlignment.Center, FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal, Foreground = active ? AiTheme.IndigoBrush : AiTheme.Muted, FontSize = 13 },
            };
            var target = id;
            tab.PointerPressed += (_, _) => { _tab = target; Rebuild(); if (target == "models") _ = RefreshProvidersAsync(); };
            Grid.SetColumn(tab, i++); grid.Children.Add(tab);
        }
        return new Border { Child = grid, Background = AiTheme.Surface, CornerRadius = new CornerRadius(11), Padding = new Thickness(2), Margin = new Thickness(14, 2, 14, 8) };
    }

    private static Button IconButton(string tipKey, string glyph, Action click)
    {
        var b = new Button { Content = glyph, Padding = new Thickness(8, 4), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = AiTheme.Muted, CornerRadius = new CornerRadius(8) };
        ToolTip.SetTip(b, Loc.T(tipKey));
        b.Click += (_, _) => click();
        return b;
    }

    private static TextBlock Small(string text, IBrush? brush = null, double size = 12) =>
        new() { Text = text, FontSize = size, Foreground = brush ?? AiTheme.Muted, TextWrapping = TextWrapping.Wrap };

    private static Button GradientButton(string text, Action click, double radius = 12, bool stretch = false)
    {
        var b = new Button
        {
            Content = new TextBlock { Text = text, Foreground = Brushes.White, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
            Background = AiTheme.Primary(), Foreground = Brushes.White, Padding = new Thickness(16, 9), CornerRadius = new CornerRadius(radius),
            HorizontalAlignment = stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Left, HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        b.Click += (_, _) => click();
        return b;
    }

    private static Border Chip(string text, Color color) => new()
    {
        Background = AiTheme.Tint(color, 30), CornerRadius = new CornerRadius(20), Padding = new Thickness(8, 2), HorizontalAlignment = HorizontalAlignment.Left,
        Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(color) },
    };

    private static Border Card(Control child) => new()
    {
        Background = Brushes.White, BorderBrush = AiTheme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(12),
        BoxShadow = AiTheme.Shadow(14, 8, 2), Child = child,
    };

    // ─────────────────────────────────────────────────── installazione ──

    private Control InstallPanel()
    {
        var status = Small("");
        var bar = new ProgressBar { Minimum = 0, Maximum = 1, IsVisible = false, Foreground = AiTheme.IndigoBrush, Height = 6 };
        Button? install = null;
        install = GradientButton(Loc.T("ia.install"), async () =>
        {
            install!.IsEnabled = false; bar.IsVisible = true; status.Foreground = AiTheme.Muted; status.Text = Loc.T("ia.installing", 0);
            try
            {
                var installer = new KodinnCliInstaller();
                var release = await installer.LatestAsync();
                var progress = new Progress<double>(p => { bar.Value = p; status.Text = Loc.T("ia.installing", (int)(p * 100)); });
                _exe = await installer.InstallAsync(release, progress);
                status.Text = Loc.T("ia.installed", release.Version);
                Rebuild(); _ = RefreshAsync();
            }
            catch (Exception ex)
            {
                status.Foreground = AiTheme.RedBrush; status.Text = Loc.T("ia.install.failed", ex.Message); install!.IsEnabled = true; bar.IsVisible = false;
            }
        });
        var browse = new Button { Content = Loc.T("ia.install.locate"), Padding = new Thickness(14, 9), CornerRadius = new CornerRadius(12), Background = AiTheme.Surface };
        browse.Click += async (_, _) =>
        {
            var top = TopLevel.GetTopLevel(this); if (top is null) return;
            var files = await top.StorageProvider.OpenFilePickerAsync(new() { Title = Loc.T("ia.install.locate"), AllowMultiple = false });
            if (files.Count == 1 && files[0].TryGetLocalPath() is { } p && File.Exists(p))
            { Environment.SetEnvironmentVariable("STILO_KODINNCLI", p); _exe = p; Rebuild(); _ = RefreshAsync(); }
        };
        var avatar = AiTheme.Avatar(64); avatar.HorizontalAlignment = HorizontalAlignment.Center;
        return new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(22, 30), Spacing = 14,
                Children =
                {
                    avatar,
                    new TextBlock { Text = Loc.T("ia.install.head"), FontWeight = FontWeight.Bold, FontSize = 18, Foreground = AiTheme.Ink, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                    new TextBlock { Text = Loc.T("ia.install.blurb"), FontSize = 13, Foreground = AiTheme.Muted, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Children = { install, browse } },
                    bar, status,
                },
            },
        };
    }

    // ──────────────────────────────────────────────────────────── chat ──

    private Control ChatPage()
    {
        var page = new DockPanel();

        var bar = new StackPanel { Margin = new Thickness(14, 0, 14, 6), Spacing = 6 };
        var providerBox = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, FontSize = 12, CornerRadius = new CornerRadius(10) };
        ToolTip.SetTip(providerBox, Loc.T("ia.prov.head"));
        var names = new List<string> { "" }; names.AddRange(_providers.Select(p => p.Name));
        providerBox.ItemsSource = names.Select(n => n.Length == 0 ? Loc.T("ia.prov.defaultone") : n).ToList();
        providerBox.SelectedIndex = Math.Max(0, names.IndexOf(_settings.Provider));
        providerBox.SelectionChanged += (_, _) => { _settings.Provider = names[Math.Max(0, providerBox.SelectedIndex)]; _settings.Save(); };

        var permBox = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, FontSize = 12, CornerRadius = new CornerRadius(10), ItemsSource = new[] { "🔒 " + Loc.T("ia.perm.ask"), "✎ " + Loc.T("ia.perm.edits"), "⚡ " + Loc.T("ia.perm.full") }, SelectedIndex = (int)_settings.Permission };
        ToolTip.SetTip(permBox, Loc.T("ia.perm.label"));
        permBox.SelectionChanged += (_, _) => { _settings.Permission = (AiPermission)Math.Max(0, permBox.SelectedIndex); _settings.Save(); };

        var fresh = new Button
        {
            Content = new TextBlock { Text = "＋ " + Loc.T("ia.new"), FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(AiTheme.Indigo) },
            Background = AiTheme.Tint(AiTheme.Indigo, 20), BorderBrush = AiTheme.Tint(AiTheme.Indigo, 80), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 6),
        };
        fresh.Click += (_, _) => NewConversation();
        var selects = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 6 };
        selects.Children.Add(providerBox);
        Grid.SetColumn(permBox, 1); selects.Children.Add(permBox);
        fresh.HorizontalAlignment = HorizontalAlignment.Left;
        bar.Children.Add(selects);
        bar.Children.Add(fresh);


        if (McpHint() is { } hint) bar.Children.Add(hint);
        DockPanel.SetDock(bar, Dock.Top); page.Children.Add(bar);

        var composer = Composer();
        DockPanel.SetDock(composer, Dock.Bottom); page.Children.Add(composer);

        if (_messages.Children.Count == 0) { _empty = EmptyState(); _messages.Children.Add(_empty); }
        page.Children.Add(_scroll);
        return page;
    }

    private Control Composer()
    {
        _input = new TextBox
        {
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 44, MaxHeight = 140, PlaceholderText = Loc.T("ia.chat.placeholder"), Text = _draft,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 14, Padding = new Thickness(6, 8),
        };
        // Incolla: il testo lo gestisce già il campo; qui si aggiungono file e immagini copiati negli appunti (che il campo ignorerebbe).
        _input.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if ((e.Key == Key.V && e.KeyModifiers.HasFlag(KeyModifiers.Control)) || (e.Key == Key.Insert && e.KeyModifiers.HasFlag(KeyModifiers.Shift))) _ = PasteAttachmentsAsync();
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _input.KeyDown += (_, e) => { if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift)) { e.Handled = true; _ = SendFromInputAsync(); } };

        _send = new Button
        {
            Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Bottom, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Background = _run is null ? AiTheme.Primary() : AiTheme.Solid(AiTheme.Red),
            Content = _run is null ? AiTheme.SendArrow(17) : AiTheme.StopSquare(12),
        };
        ToolTip.SetTip(_send, _run is null ? Loc.T("ia.send") : Loc.T("ia.stop"));
        // Si agisce alla PRESSIONE, non al rilascio: se tra pressione e rilascio il campo perde il focus e la barra cambia altezza, il «Click» andrebbe perso (serviva un secondo tocco).
        _send.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(_send).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            if (_run is not null) _run.Cancel(); else _ = SendFromInputAsync();
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        var clip = new Button
        {
            Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Bottom, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Content = new Avalonia.Controls.Shapes.Path
            {
                Width = 18, Height = 18, Stretch = Stretch.Uniform, Stroke = AiTheme.Muted, StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
                Data = Geometry.Parse("M21.44 11.05l-9.19 9.19a6 6 0 0 1-8.49-8.49l9.19-9.19a4 4 0 0 1 5.66 5.66l-9.2 9.19a2 2 0 0 1-2.83-2.83l8.49-8.48"),
            },
        };
        ToolTip.SetTip(clip, Loc.T("ia.file.tip"));
        clip.Click += async (_, _) => await PickFilesAsync();

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 2 };
        row.Children.Add(clip);
        Grid.SetColumn(_input, 1); row.Children.Add(_input);
        Grid.SetColumn(_send, 2); row.Children.Add(_send);

        var inner = new StackPanel { Spacing = 4 };
        if (_attachments.Count > 0)
        {
            var chips = new WrapPanel { Margin = new Thickness(4, 2, 4, 0) };
            foreach (var file in _attachments.ToList())
            {
                var remove = new TextBlock { Text = " ✕", Foreground = AiTheme.Muted, Cursor = new Cursor(StandardCursorType.Hand), FontSize = 11 };
                var f = file;
                remove.PointerPressed += (_, _) => { _draft = _input?.Text ?? ""; _attachments.Remove(f); Rebuild(); };
                chips.Children.Add(new Border
                {
                    Margin = new Thickness(0, 2, 6, 2), Padding = new Thickness(9, 4), CornerRadius = new CornerRadius(12), Background = AiTheme.Tint(AiTheme.Blue, 24), BorderBrush = AiTheme.Tint(AiTheme.Blue, 90), BorderThickness = new Thickness(1),
                    Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = "📎 " + Path.GetFileName(file), FontSize = 12, Foreground = new SolidColorBrush(AiTheme.Blue), MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis }, remove } },
                });
            }
            inner.Children.Add(chips);
        }
        inner.Children.Add(row);
        return new Border
        {
            Margin = new Thickness(12, 4, 12, 12), Padding = new Thickness(6, 4, 8, 8), CornerRadius = new CornerRadius(20), Background = Brushes.White,
            BorderBrush = AiTheme.Line, BorderThickness = new Thickness(1), BoxShadow = AiTheme.Shadow(26, 14, 3), Child = inner,
        };
    }

    private async Task PasteAttachmentsAsync()
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard; if (clipboard is null) return;
            var added = false;
            var files = await Avalonia.Input.Platform.ClipboardExtensions.TryGetFilesAsync(clipboard);
            if (files is not null)
                foreach (var f in files)
                    if (f.TryGetLocalPath() is { Length: > 0 } path && File.Exists(path) && !_attachments.Contains(path)) { _attachments.Add(path); McpSettings.GrantFile(path); added = true; }
            if (!added && await Avalonia.Input.Platform.ClipboardExtensions.TryGetBitmapAsync(clipboard) is { } bitmap)
            {
                var folder = Path.Combine(AppData.Dir, "ai", "pasted"); Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, "image-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
                bitmap.Save(file); _attachments.Add(file); McpSettings.GrantFile(file); added = true;
            }
            if (added) { _draft = _input?.Text ?? ""; Rebuild(); }
        }
        catch (Exception) { /* appunti non leggibili: resta l'incolla di testo normale */ }
    }

    private async Task PickFilesAsync()
    {
        var top = TopLevel.GetTopLevel(this); if (top is null) return;
        var stilo = FileFormats.AllExtensions.Select(e => "*" + e).ToList();
        var files = await top.StorageProvider.OpenFilePickerAsync(new()
        {
            Title = Loc.T("ia.file.tip"), AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType(Loc.T("ia.file.stilo")) { Patterns = stilo }, new FilePickerFileType(Loc.T("ia.file.all")) { Patterns = ["*"] }],
        });
        _draft = _input?.Text ?? "";
        foreach (var f in files)
            if (f.TryGetLocalPath() is { Length: > 0 } path && !_attachments.Contains(path)) { _attachments.Add(path); McpSettings.GrantFile(path); }
        Rebuild();
    }

    /// <summary>Schermata iniziale: saluto, e qualche richiesta da un clic.</summary>
    private Control EmptyState()
    {
        var avatar = AiTheme.Avatar(56); avatar.HorizontalAlignment = HorizontalAlignment.Center;
        var chips = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var (key, color) in new[] { ("summarize", AiTheme.Indigo), ("proofread", AiTheme.Green), ("translate", AiTheme.Amber), ("explain", AiTheme.Blue) })
        {
            var k = key;
            var chip = new Border
            {
                Margin = new Thickness(3), Padding = new Thickness(12, 7), CornerRadius = new CornerRadius(18), Cursor = new Cursor(StandardCursorType.Hand),
                Background = AiTheme.Tint(color, 26), BorderBrush = AiTheme.Tint(color, 80), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = Loc.T("ia.task." + key), FontSize = 13, Foreground = new SolidColorBrush(color), FontWeight = FontWeight.SemiBold },
            };
            chip.PointerPressed += (_, _) => _ = AskAsync(Loc.T("ia.task." + k + ".prompt"));
            chips.Children.Add(chip);
        }
        return new StackPanel
        {
            Margin = new Thickness(6, 30, 6, 0), Spacing = 8,
            Children =
            {
                avatar,
                new TextBlock { Text = Loc.T("ia.chat.hello"), FontSize = 22, FontWeight = FontWeight.Bold, Foreground = AiTheme.Ink, HorizontalAlignment = HorizontalAlignment.Center },
                new TextBlock { Text = Loc.T("ia.chat.empty"), FontSize = 13, Foreground = AiTheme.Muted, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                chips,
            },
        };
    }

    /// <summary>Un avviso se l'assistente non può usare i documenti aperti perché il server MCP di Stilo è spento.</summary>
    private Control? McpHint()
    {
        if (McpHost.Instance.IsRunning) return null;
        var enable = GradientButton(Loc.T("ia.mcp.enable"), async () =>
        {
            McpSettings.Instance.Enabled = true; McpSettings.Instance.WizardDone = true; McpSettings.Instance.Save();
            await McpHost.Instance.StartAsync();
            Rebuild();
        }, radius: 10);
        enable.Padding = new Thickness(12, 5);
        return new Border
        {
            Background = AiTheme.Tint(AiTheme.Indigo, 18), BorderBrush = AiTheme.Tint(AiTheme.Indigo, 60), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(10),
            Child = new StackPanel { Spacing = 6, Children = { Small(Loc.T("ia.mcp.off"), AiTheme.Ink), enable } },
        };
    }

    private void NewConversation()
    {
        _run?.Cancel();
        _chat?.Reset();
        _messages.Children.Clear();
        Rebuild();
    }

    private async Task SendFromInputAsync()
    {
        var text = _input?.Text?.Trim();
        if (string.IsNullOrEmpty(text) || _run is not null) return;
        _input!.Text = ""; _draft = "";
        await AskAsync(text);
    }

    /// <summary>Invia una richiesta (scritta dall'utente o scelta tra le attività) e mostra il lavoro mano a mano.</summary>
    private async Task AskAsync(string userText)
    {
        if (_exe is null || _run is not null) return;
        _tab = "chat"; Rebuild();
        if (_empty is not null) { _messages.Children.Remove(_empty); _empty = null; }

        var shown = userText;
        if (_attachments.Count > 0)
        {
            shown += "\n" + string.Join("\n", _attachments.Select(a => "📎 " + Path.GetFileName(a)));
            userText += "\n\n" + Loc.T("ia.file.prefix") + "\n" + string.Join("\n", _attachments.Select(a => "- " + a));
            _attachments.Clear();
        }
        _messages.Children.Add(AiMessages.User(shown));
        var message = new AssistantMessage(a => _ = AskAsync(a), () => { _input?.Focus(); });
        _messages.Children.Add(message);
        ScrollDown();

        _chat ??= new KodinnCliChat(_exe, WorkingFolder());
        _chat.Provider = string.IsNullOrEmpty(_settings.Provider) ? null : _settings.Provider;
        _chat.Permission = _settings.Permission;
        // Kodinn dentro Stilo lavora con gli strumenti di Stilo: se il server MCP è spento lo si accende ora (le scritture restano sotto la conferma di Stilo).
        if (!McpHost.Instance.IsRunning)
        {
            try { McpSettings.Instance.Enabled = true; McpSettings.Instance.WizardDone = true; McpSettings.Instance.Save(); await McpHost.Instance.StartAsync(); }
            catch (Exception ex) { message.Fail(ex.Message); return; }
        }
        _chat.SystemPrompt = McpHost.Instance.IsRunning ? Loc.T("ia.system") : null;
        _chat.StiloMcp = McpHost.Instance.IsRunning ? (McpHost.Instance.Url, _settings.Permission == AiPermission.Full ? McpHost.DockToken : McpSettings.Instance.Token) : null;

        _run = new CancellationTokenSource();
        Rebuild();   // il pulsante diventa «ferma»
        var hadText = false;
        try
        {
            await foreach (var e in _chat.SendAsync(ContextPrefix() + userText, _run.Token))
            {
                switch (e.Kind)
                {
                    case ChatEventKind.Text: message.AppendText(e.Text); hadText = true; ScrollDown(); break;
                    case ChatEventKind.ToolUse: message.AddTool(e.ToolId ?? Guid.NewGuid().ToString("N"), e.Tool ?? "?", e.Text); ScrollDown(); break;
                    case ChatEventKind.ToolResult: message.CompleteTool(e.ToolId, !e.IsError); break;
                    case ChatEventKind.Finished:
                        if (e.IsError) message.Fail(Loc.T("ia.chat.error", e.Text));
                        else
                        {
                            message.Finish(e.Text.Length > 0 ? e.Text : Loc.T("ia.chat.done"), e.InputTokens + e.OutputTokens, hadText);
                        }
                        ScrollDown(); break;
                }
            }
        }
        catch (OperationCanceledException) { message.Stopped(); }
        catch (Exception ex) { message.Fail(Loc.T("ia.chat.error", ex.Message)); }
        finally { _run.Dispose(); _run = null; Rebuild(); ScrollDown(); }
    }

    private void ScrollDown() => Dispatcher.UIThread.Post(() => _scroll.ScrollToEnd(), DispatcherPriority.Background);

    /// <summary>Cosa sa l'assistente del documento in primo piano: titolo, modulo, percorso e l'id per gli strumenti di Stilo.</summary>
    private string ContextPrefix()
    {
        var rule = $"[Stilo Office] {Loc.T("ia.hitl.rule")}\n";
        var s = OfficeShellState.Instance.ActiveSession;
        if (s is null) return rule + "\n";
        var path = string.IsNullOrEmpty(s.Path) ? "" : $" — {s.Path}";
        return $"{rule}[Stilo Office] {Loc.T("ia.context", s.Title, s.Module.ToString(), s.Id.ToString())}{path}\n\n";
    }

    private static string WorkingFolder()
    {
        var path = OfficeShellState.Instance.ActiveSession?.Path;
        if (!string.IsNullOrEmpty(path) && Path.GetDirectoryName(path) is { Length: > 0 } dir && Directory.Exists(dir)) return dir;
        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    // ───────────────────────────────────────────────────────── attività ──

    private static readonly (string Key, string Glyph, Color Color)[] Tasks =
    [
        ("summarize", "☰", AiTheme.Indigo), ("proofread", "✓", AiTheme.Green), ("translate", "⇄", AiTheme.Amber), ("improve", "✦", AiTheme.Pink),
        ("explain", "?", AiTheme.Blue), ("formula", "ƒ", AiTheme.Teal), ("slides", "▭", AiTheme.Orange), ("outline", "≣", AiTheme.Violet),
        ("cv", "◉", AiTheme.Indigo), ("letter", "✉", AiTheme.Pink), ("report", "▤", AiTheme.Blue), ("minutes", "✎", AiTheme.Green), ("checklist", "☑", AiTheme.Teal),
        ("sheet", "▦", AiTheme.Green), ("budget", "€", AiTheme.Amber), ("analyze", "∑", AiTheme.Violet), ("extract", "⤓", AiTheme.Orange),
        ("deck", "▶", AiTheme.Pink), ("diagram", "◇", AiTheme.Violet), ("project", "▥", AiTheme.Blue), ("risks", "⚠", AiTheme.Red),
        ("pdf", "▣", AiTheme.Red), ("convert", "⇆", AiTheme.Amber), ("image", "◐", AiTheme.Teal), ("compare", "⇔", AiTheme.Orange), ("anything", "∞", AiTheme.Indigo),
    ];

    private Control TasksPage()
    {
        var panel = new StackPanel { Margin = new Thickness(14, 0, 14, 14), Spacing = 8 };
        panel.Children.Add(Small(Loc.T("ia.tasks.blurb")));
        foreach (var (key, glyph, color) in Tasks)
        {
            var darker = Color.FromArgb(255, (byte)Math.Max(0, color.R - 40), (byte)Math.Max(0, color.G - 40), (byte)Math.Max(0, color.B - 20));
            var icon = new Border
            {
                Width = 36, Height = 36, CornerRadius = new CornerRadius(11), Background = AiTheme.Gradient(color, darker),
                Child = new TextBlock { Text = glyph, Foreground = Brushes.White, FontSize = 17, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
            grid.Children.Add(icon);
            var title = new TextBlock { Text = Loc.T("ia.task." + key), FontWeight = FontWeight.SemiBold, FontSize = 14, Foreground = AiTheme.Ink, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(title, 1); grid.Children.Add(title);
            var arrow = new TextBlock { Text = "›", FontSize = 20, Foreground = new SolidColorBrush(color), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(arrow, 2); grid.Children.Add(arrow);
            var card = Card(grid); card.Cursor = new Cursor(StandardCursorType.Hand); card.Padding = new Thickness(10);
            var k = key;
            card.PointerPressed += (_, _) => _ = AskAsync(Loc.T("ia.task." + k + ".prompt"));
            panel.Children.Add(card);
        }
        return new ScrollViewer { Content = panel };
    }

    // ───────────────────────────────────────────────────────── modelli ──

    private Control ModelsPage()
    {
        var panel = new StackPanel { Margin = new Thickness(14, 0, 14, 14), Spacing = 10 };
        panel.Children.Add(Small(Loc.T("ia.prov.blurb")));
        if (_providerNote is not null) panel.Children.Add(new Border { Background = AiTheme.Tint(AiTheme.Indigo, 20), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 7), Child = Small(_providerNote, AiTheme.Ink) });

        panel.Children.Add(GradientButton("✦  " + Loc.T("ia.prov.usefree"), () => _ = SaveProviderAsync("free-router", "free-router", "auto", null, null, makeDefault: true), radius: 14, stretch: true));

        foreach (var p in _providers)
        {
            var (kindText, kindColor) = p.IsFreeRouter ? (Loc.T("ia.prov.free"), AiTheme.Amber) : p.IsLocal ? (Loc.T("ia.prov.local"), AiTheme.Green) : (Loc.T("ia.prov.cloud"), AiTheme.Blue);
            var pn = p.Name;
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            head.Children.Add(new TextBlock { Text = p.Name, FontWeight = FontWeight.Bold, FontSize = 14, Foreground = AiTheme.Ink, TextTrimming = TextTrimming.CharacterEllipsis });
            var kind = Chip(kindText, kindColor); Grid.SetColumn(kind, 1); head.Children.Add(kind);

            var use = new Button { Content = p.IsDefault ? "✓ " + Loc.T("ia.prov.current") : Loc.T("ia.prov.setdefault"), IsEnabled = !p.IsDefault, Padding = new Thickness(12, 5), CornerRadius = new CornerRadius(10), FontSize = 12, Background = p.IsDefault ? AiTheme.Tint(AiTheme.Green, 30) : AiTheme.Surface };
            use.Click += async (_, _) => await Run(() => KodinnCliProviders.SetDefaultAsync(_exe!, pn), Loc.T("ia.prov.defaultset", pn));
            var remove = new Button { Content = _confirmRemove == pn ? Loc.T("ia.prov.sure") : Loc.T("ia.prov.remove"), Padding = new Thickness(12, 5), CornerRadius = new CornerRadius(10), FontSize = 12, Foreground = AiTheme.RedBrush, Background = AiTheme.Tint(AiTheme.Red, 14) };
            remove.Click += async (_, _) =>
            {
                if (_confirmRemove != pn) { _confirmRemove = pn; Rebuild(); return; }
                _confirmRemove = null;
                await Run(() => KodinnCliProviders.RemoveAsync(_exe!, pn), Loc.T("ia.prov.removed", pn));
            };
            var stack = new StackPanel
            {
                Spacing = 6,
                Children = { head, new TextBlock { Text = p.Model, FontFamily = AiTheme.Mono, FontSize = 11.5, Foreground = AiTheme.Muted, TextTrimming = TextTrimming.CharacterEllipsis }, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { use, remove } } },
            };
            var card = Card(stack);
            card.BorderBrush = p.IsDefault ? AiTheme.Tint(AiTheme.Green, 120) : AiTheme.Line;
            panel.Children.Add(card);
        }

        panel.Children.Add(AddProviderForm());
        return new ScrollViewer { Content = panel };
    }

    private Control AddProviderForm()
    {
        var presets = _presets.Count > 0 ? _presets : [new ProviderPreset("openai-compatible", "openai-compatible", "OpenAI-compatible", null)];
        var kindBox = new ComboBox { ItemsSource = presets.Select(p => $"{p.Name} — {p.Description}").ToList(), SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch, CornerRadius = new CornerRadius(10), FontSize = 12 };
        TextBox Field(string placeholder, char? password = null) => new() { PlaceholderText = placeholder, CornerRadius = new CornerRadius(10), FontSize = 13, PasswordChar = password ?? default };
        var nameBox = Field(Loc.T("ia.prov.name"));
        var modelBox = Field(Loc.T("ia.prov.model"));
        var urlBox = Field(Loc.T("ia.prov.url"));
        var keyBox = Field(Loc.T("ia.prov.key"), '•');
        var hint = Small("");

        void Apply()
        {
            var p = presets[Math.Max(0, kindBox.SelectedIndex)];
            nameBox.Text = p.Name; urlBox.Text = p.BaseUrl ?? "";
            urlBox.IsVisible = p.Kind != "free-router" && p.Kind != "desireeia";
            keyBox.IsVisible = p.NeedsApiKey;
            modelBox.Text = p.IsFreeRouter ? "auto" : "";
            modelBox.PlaceholderText = p.Kind == "desireeia" ? Loc.T("ia.prov.model.gguf") : p.Kind == "ollama" ? Loc.T("ia.prov.model.ollama") : Loc.T("ia.prov.model");
            hint.Text = p.IsLocal ? Loc.T("ia.prov.hint.local") : p.IsFreeRouter ? Loc.T("ia.prov.hint.free") : Loc.T("ia.prov.hint.cloud");
        }
        kindBox.SelectionChanged += (_, _) => Apply();
        Apply();

        var save = GradientButton(Loc.T("ia.prov.save"), async () =>
        {
            var p = presets[Math.Max(0, kindBox.SelectedIndex)];
            if (string.IsNullOrWhiteSpace(modelBox.Text)) { _providerNote = Loc.T("ia.prov.needmodel"); Rebuild(); return; }
            await SaveProviderAsync(nameBox.Text ?? p.Name, p.Kind, modelBox.Text.Trim(), urlBox.IsVisible ? urlBox.Text : null, keyBox.IsVisible ? keyBox.Text : null, makeDefault: false);
        }, radius: 12, stretch: true);

        return Card(new StackPanel
        {
            Spacing = 8,
            Children = { new TextBlock { Text = "＋  " + Loc.T("ia.prov.add"), FontWeight = FontWeight.Bold, FontSize = 14, Foreground = AiTheme.Ink }, kindBox, nameBox, modelBox, urlBox, keyBox, hint, save },
        });
    }

    private async Task SaveProviderAsync(string name, string kind, string model, string? url, string? key, bool makeDefault)
    {
        var safe = KodinnCliProviders.SafeName(name);
        await Run(() => KodinnCliProviders.AddAsync(_exe!, safe, kind, model, url, key, makeDefault), Loc.T("ia.prov.saved", safe));
    }

    /// <summary>Esegue un comando di Kodinn, poi rilegge l'elenco e mostra l'esito (mai la chiave API).</summary>
    private async Task Run(Func<Task<(int ExitCode, string Output)>> action, string success)
    {
        try
        {
            var (code, output) = await action();
            _providerNote = code == 0 ? success : Loc.T("ia.prov.failed", Trim(output));
        }
        catch (Exception ex) { _providerNote = Loc.T("ia.prov.failed", ex.Message); }
        await RefreshProvidersAsync();
    }

    private static string Trim(string s) { s = s.Trim(); return s.Length > 200 ? s[..200] + "…" : s; }

    // ───────────────────────────────────────────────────────── dati ──

    /// <summary>Cerca Kodinn e, se c'è, carica i provider.</summary>
    public async Task RefreshAsync()
    {
        _exe = await Task.Run(() => KodinnCliLocator.Find());
        if (_exe is not null) await RefreshProvidersAsync(); else Rebuild();
    }

    private async Task RefreshProvidersAsync()
    {
        if (_exe is null) return;
        try
        {
            _providers = await KodinnCliProviders.ListAsync(_exe);
            if (_presets.Count == 0) _presets = await KodinnCliProviders.KindsAsync(_exe);
        }
        catch (Exception ex) { _providerNote = Loc.T("ia.prov.failed", ex.Message); }
        Dispatcher.UIThread.Post(Rebuild);
    }
}
