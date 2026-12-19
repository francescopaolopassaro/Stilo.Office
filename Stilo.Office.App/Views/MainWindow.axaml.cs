using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Stilo.Calc.Xlsx;
using Stilo.Documents.Presentation;
using Stilo.Office.App.Systems;
using Stilo.Office.Blazor;
using Stilo.Office.Blazor.Documents;
using Stilo.Office.Core;
using Stilo.Office.App.Views.Ai;
using Stilo.Office.App.Views.Images;
using Stilo.Office.Images.Engine;
using Stilo.Office.Images.IO;

namespace Stilo.Office.App.Views;

/// <summary>
/// Finestra di Stilo Office: la chrome (barra con logo e menu Stilo, rail dei moduli, tab delle
/// sessioni, home) è tutta Avalonia; dentro la WebView vive solo il contenuto dei moduli (Blazor).
/// </summary>
public partial class MainWindow : Window
{
    private static readonly FilePickerFileType StiloFiles = new(Loc.T("filter.stilo"))
    {
        Patterns = FileFormats.AllExtensions.Select(e => "*" + e).ToArray(),
    };

    private readonly OfficeShellState _state = OfficeShellState.Instance;
    private BlazorHost? _host;

    public MainWindow()
    {
        InitializeComponent();
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        FitToWorkingArea();

        // Ponti verso il lato Blazor: dialoghi nativi di apertura/salvataggio.
        NativeBridge.OpenFile = PickOpenFileAsync;
        NativeBridge.SaveFile = PickSaveFileAsync;

        Project.ProjectActions.OpenInApp = p => { OpenPath(p); return FileFormats.IsSupported(p); };
        Project.ProjectActions.BrowseTemplates = () => { BringToFront([]); _state.ActivateOrCreate(OfficeModule.Home); };
        Project.ProjectActions.NewIn = m => { BringToFront([]); _state.NewSession(m); };
        Calendar.CalActions.OpenInApp = p => { OpenPath(p); return FileFormats.IsSupported(p); };
        Calendar.ReminderPopup.OpenCalendar = () => Dispatcher.UIThread.Post(() => { BringToFront([]); _state.ActivateOrCreate(OfficeModule.Calendar); });
        Stilo.Office.Core.Calendar.ReminderService.Instance.Due += Calendar.ReminderPopup.Show;
        Stilo.Office.Core.Calendar.ReminderService.Instance.Start();

        _state.Changed += OnShellChanged;
        _state.FullscreenRequested += OnFullscreenRequested;
        OfficeRecents.Changed += OnRecentsChanged;
        Loc.Instance.Changed += OnLanguageChanged;
        if (Core.Ai.AiSettings.Instance.DockOpen) ShowAi(true);   // la dock Intelligenza Artificiale si riapre se era aperta
        OfficeRecents.PruneMissing();
        PopulateRecentMenu();
        RefreshChrome();

        // Primo avvio: configurazione guidata (lingua, associazioni file).
        if (!OfficeSetup.IsDone) Dispatcher.UIThread.Post(ShowSetupWizard, DispatcherPriority.Background);

        if (_host is null)
        {
            try
            {
                // Il WebView nativo viene creato in modo asincrono: aspetta che l'adapter sia pronto
                // (altrimenti la navigazione iniziale potrebbe essere persa).
                await WaitForAdapterAsync(TimeSpan.FromSeconds(15));

                _host = new BlazorHost(WebView);
                await _host.StartAsync();
                Console.WriteLine("[Stilo.Office] Host Blazor avviato su " + _host.Origin);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[Stilo.Office] Avvio host Blazor fallito: " + ex);
                try
                {
                    WebView.NavigateToString(
                        "<!DOCTYPE html><html><body style=\"font-family:sans-serif;background:#f4f6fb;color:#1f2430;padding:40px\">" +
                        "<h2>Impossibile avviare Stilo Office</h2><pre style=\"white-space:pre-wrap\">" +
                        System.Net.WebUtility.HtmlEncode(ex.ToString()) + "</pre></body></html>",
                        new Uri("http://127.0.0.1/"));
                }
                catch (Exception ex2)
                {
                    Console.Error.WriteLine("[Stilo.Office] Anche il fallback è fallito: " + ex2.Message);
                }
            }
        }

        // File aperti da riga di comando, dalle associazioni o inviati da un'istanza secondaria
        // (apre .docx → Stilo Office → Writer). Una sessione per file, senza duplicati.
        // Attende il primo render di Blazor: aprire prima fa montare Writer/Calc su un circuito non pronto (errore + «Ricarica»).
        await Task.WhenAny(_state.UiReady, Task.Delay(TimeSpan.FromSeconds(15)));
        await Task.Delay(300);

        var launchFiles = Program.LaunchArguments.Concat(Program.PendingLaunches).ToArray();
        Program.PendingLaunches.Clear();
        foreach (var arg in launchFiles)
        {
            if (arg == "--new") { RequestNewDocument(); continue; }
            if (arg.StartsWith("--template=", StringComparison.Ordinal)) { Stilo.Office.Blazor.Documents.TemplateFactory.Open(arg["--template=".Length..]); continue; }
            if (!File.Exists(arg)) continue;
            Console.WriteLine("[Stilo.Office] Apertura da riga di comando: " + arg);
            OpenPath(arg);
        }
    }

    /// <summary>
    /// Porta la finestra in primo piano aprendo i file ricevuti da un'istanza secondaria
    /// (doppio clic su un documento mentre Stilo Office è già in esecuzione).
    /// </summary>
    public void BringToFront(string[] paths)
    {
        foreach (var path in paths.Where(File.Exists))
        {
            Console.WriteLine("[Stilo.Office] Apertura inoltrata da un'altra istanza: " + path);
            OpenPath(path);
        }

        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
    }

    // ── Azioni della chrome ────────────────────────────────────────────────────────────────

    /// <summary>Nuovo documento: il wizard nativo sceglie il modulo.</summary>
    public void RequestNewDocument()
    {
        // Niente dialogo: la home mostra l elenco delle app al posto dei modelli.
        _state.ShowHome();
        Home.ShowAppPicker();
    }

    /// <summary>Nuova immagine: dialogo con nome, dimensioni e sfondo.</summary>
    public async void RequestNewImage()
    {
        var spec = await new NewImageWindow().ShowDialog<NewImageSpec?>(this);
        if (spec is null) return;
        var session = _state.NewSession(OfficeModule.Images, null, spec.Name);
        session.Document = new ImageDoc(spec.Width, spec.Height, spec.Background);
    }

    /// <summary>Apri file con il dialogo nativo; il modulo è scelto dall'estensione.</summary>
    public async void RequestOpenFile()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("dlg.open.title"),
            AllowMultiple = false,
            FileTypeFilter = [StiloFiles, FilePickerFileTypes.All],
        });

        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (path is not null) OpenPath(path);
    }

    /// <summary>Apre un percorso (anche già aperto: in quel caso porta in primo piano la tab).</summary>
    public void OpenPath(string path)
    {
        try
        {
            path = Path.GetFullPath(path);
        }
        catch
        {
            return;
        }

        if (!FileFormats.IsSupported(path))
        {
            Console.WriteLine("[Stilo.Office] Formato non supportato: " + path);
            return;
        }

        OfficeRecents.Add(path);

        var existing = _state.FindByPath(path);
        if (existing is not null)
        {
            _state.Activate(existing);
            return;
        }

        var module = FileFormats.ModuleOf(path);
        if (module == OfficeModule.Home) return;
        _state.NewSession(module, path);
        Console.WriteLine($"[Stilo.Office] Aperto {path} → {FileFormats.LabelOf(module)}");
    }

    private void OnNewClick(object? sender, RoutedEventArgs e) => RequestNewDocument();

    private void OnOpenClick(object? sender, RoutedEventArgs e) => RequestOpenFile();

    private void OnAssociationsClick(object? sender, RoutedEventArgs e) =>
        new SettingsWindow { StartTab = 1 }.ShowDialog(this);

    private void OnSettingsClick(object? sender, RoutedEventArgs e) =>
        new SettingsWindow { StartTab = 0 }.ShowDialog(this);

    // ── Intelligenza Artificiale: dock agganciata a destra o staccata in una finestra ───────
    private AiDock? _aiDock;
    private AiWindow? _aiWindow;

    private AiDock Ai()
    {
        if (_aiDock is not null) return _aiDock;
        _aiDock = new AiDock();
        _aiDock.CloseRequested += () => ShowAi(false);
        _aiDock.DetachToggled += ToggleAiDetached;
        return _aiDock;
    }

    private void OnAiClick(object? sender, RoutedEventArgs e) =>
        ShowAi(_aiWindow is null && !AiDockHost.IsVisible);

    private void ShowAi(bool show)
    {
        var dock = Ai();
        if (!show)
        {
            AiDockHost.IsVisible = false; AiDockHost.Child = null;
            var w = _aiWindow; _aiWindow = null; dock.IsDetached = false;
            if (w is not null) { w.Content = null; w.Close(); }
        }
        else if (_aiWindow is not null) _aiWindow.Activate();
        else { AiDockHost.Child = dock; AiDockHost.IsVisible = true; }
        Core.Ai.AiSettings.Instance.DockOpen = show; Core.Ai.AiSettings.Instance.Save();
    }

    private void ToggleAiDetached()
    {
        var dock = Ai();
        if (_aiWindow is null)
        {
            AiDockHost.Child = null; AiDockHost.IsVisible = false;
            dock.IsDetached = true;
            _aiWindow = new AiWindow(dock);
            _aiWindow.Closed += (_, _) => { if (_aiWindow is not null) ShowAi(false); };   // chiusa con la X: la dock si chiude
            _aiWindow.Show(this);
        }
        else
        {
            var w = _aiWindow; _aiWindow = null; w.Content = null; w.Close();
            dock.IsDetached = false; AiDockHost.Child = dock; AiDockHost.IsVisible = true;
        }
    }

    // ── Nuove voci menu superiore ────────────────────────────────────────────────────────

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (_state.ActiveSession is null) return;
        _ = SaveSessionAsync(_state.ActiveSession);
    }

    private async void OnSaveAsClick(object? sender, RoutedEventArgs e)
    {
        if (_state.ActiveSession is null) return;
        await SaveSessionAsync(_state.ActiveSession, forceSaveAs: true);
    }

    private async void OnCloseTabMenuClick(object? sender, RoutedEventArgs e)
    {
        if (_state.ActiveSession is null) return;
        if (await ConfirmCloseAsync(_state.ActiveSession)) _state.Close(_state.ActiveSession);
    }

    private void OnExitClick(object? sender, RoutedEventArgs e) => Close();

    private void OnLanguageChanged() => Dispatcher.UIThread.Post(() =>
    {
        PopulateRecentMenu();
        RefreshChrome();
    });

    /// <summary>Configurazione guidata (lingua, associazioni file): primo avvio o richiamata da Aiuto/Impostazioni.</summary>
    public void ShowSetupWizard() => new SetupWizardWindow().ShowDialog(this);

    private void OnSetupWizardClick(object? sender, RoutedEventArgs e) => ShowSetupWizard();

    private void OnAboutClick(object? sender, RoutedEventArgs e)
    {
        // La scheda Generale di Impostazioni mostra già versione, eseguibile, piattaforma e formati.
        new SettingsWindow { StartTab = 0 }.ShowDialog(this);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;

        // Scorciatoie globali della finestra (dentro la WebView ci pensa il browser).
        // La stampa (Ctrl+P) è dei componenti Stilo dentro la WebView: qui non la intercettiamo.
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.O)
        {
            e.Handled = true;
            RequestOpenFile();
        }
    }

    // ── File recenti ─────────────────────────────────────────────────────────────────────

    private void OnRecentsChanged() => Dispatcher.UIThread.Post(PopulateRecentMenu);

    /// <summary>Ricostruisce la voce «Apri recenti» del menu Stilo dall'elenco persistito.</summary>
    private void PopulateRecentMenu()
    {
        var items = OfficeRecents.Items;
        RecentMenuItem.Items.Clear();

        if (items.Count == 0)
        {
            RecentMenuItem.Header = Loc.T("menu.recent.none");
            RecentMenuItem.IsEnabled = false;
            return;
        }

        RecentMenuItem.Header = Loc.T("menu.recent");
        RecentMenuItem.IsEnabled = true;

        foreach (var path in items.Take(10))
        {
            var item = new MenuItem
            {
                Header = Path.GetFileName(path),
            };
            Avalonia.Controls.ToolTip.SetTip(item, path);
            var target = path;
            item.Click += (_, _) => OpenPath(target);
            RecentMenuItem.Items.Add(item);
        }

        RecentMenuItem.Items.Add(new Separator());
        var clear = new MenuItem { Header = Loc.T("menu.recent.clear") };
        clear.Click += (_, _) => OfficeRecents.Clear();
        RecentMenuItem.Items.Add(clear);
    }

    // ── Chiusura sessioni con conferma di salvataggio ────────────────────────────────────

    private async void OnCloseTabClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: OfficeSession session }) return;
        if (await ConfirmCloseAsync(session)) _state.Close(session);
    }

    /// <summary>True se la sessione può essere chiusa (non modificata, o salvata/di volta in lasciata).</summary>
    private async Task<bool> ConfirmCloseAsync(OfficeSession session)
    {
        if (!session.IsDirty) return true;

        var choice = await new ConfirmSaveWindow
        {
            Message = Loc.T("dlg.confirm.message", session.Title),
        }.ShowDialog<ConfirmSaveChoice>(this);

        if (choice == ConfirmSaveChoice.Cancel) return false;
        if (choice == ConfirmSaveChoice.Discard) return true;
        return await SaveSessionAsync(session);
    }

    /// <summary>
    /// Salva la sessione dal lato nativo (stesse regole delle pagine Blazor: riusa il file se il
    /// formato è scrittibile, altrimenti «Salva con nome»). True se il salvataggio è riuscito.
    /// </summary>
    private async Task<bool> SaveSessionAsync(OfficeSession session, bool forceSaveAs = false)
    {
        try
        {
            if (session.Module == OfficeModule.Calendar) return true;   // il calendario salva da solo a ogni modifica

            string? path = session.Path;
            var ext = FileFormats.ExtensionOf(path ?? "");

            switch (session.Module)
            {
                case OfficeModule.Writer:
                {
                    var html = (session.Document as WriterDoc)?.Html ?? "";
                    bool reuse = !forceSaveAs && path is not null &&
                                 ext is ".docx" or ".html" or ".htm" or ".md" or ".markdown" or ".txt";
                    if (!reuse)
                    {
                        path = await PickSaveFileAsync(
                            Path.GetFileNameWithoutExtension(path ?? "documento") + ".docx", [".docx"]);
                        if (path is null) return false;
                    }
                    var target = path!;
                    await Task.Run(() => DocumentIO.SaveWriter(html, target));
                    break;
                }
                case OfficeModule.Calc:
                {
                    if ((session.Document as CalcDoc)?.Engine is not { } engine) return false;
                    bool reuse = !forceSaveAs && path is not null && ext is ".xlsx" or ".xlsm" or ".xltx";
                    if (!reuse)
                    {
                        path = await PickSaveFileAsync(
                            Path.GetFileNameWithoutExtension(path ?? "foglio") + ".xlsx", [".xlsx"]);
                        if (path is null) return false;
                    }
                    var target = path!;
                    var bytes = await Task.Run(() => XlsxWorkbook.Export(engine));
                    await Task.Run(() => DocumentIO.WriteFile(target, bytes));
                    break;
                }
                case OfficeModule.Presentations:
                {
                    if ((session.Document as DeckDoc)?.Deck is not { } deck) return false;
                    bool reuse = !forceSaveAs && path is not null && ext is ".pptx" or ".potx";
                    if (!reuse)
                    {
                        path = await PickSaveFileAsync(
                            Path.GetFileNameWithoutExtension(path ?? "presentazione") + ".pptx", [".pptx"]);
                        if (path is null) return false;
                    }
                    var target = path!;
                    var bytes = await Task.Run(() => PptxExport.Export(deck));
                    await Task.Run(() => DocumentIO.WriteFile(target, bytes));
                    break;
                }
                case OfficeModule.Pdf:
                {
                    if ((session.Document as PdfDoc)?.Bytes is not { } bytes) return false;
                    bool reuse = !forceSaveAs && path is not null && ext == ".pdf";
                    if (!reuse)
                    {
                        path = await PickSaveFileAsync(
                            Path.GetFileNameWithoutExtension(path ?? "documento") + ".pdf", [".pdf"]);
                        if (path is null) return false;
                    }
                    var target = path!;
                    await Task.Run(() => DocumentIO.WriteFile(target, bytes));
                    break;
                }
                case OfficeModule.Diagrams:
                {
                    if ((session.Document as DiagramDoc)?.Snapshot is not { } snapshot) return false;
                    bool reuse = !forceSaveAs && path is not null && ext is ".vsdx" or ".mmd" or ".mermaid" or ".sdi";
                    if (!reuse)
                    {
                        path = await PickSaveFileAsync(
                            Path.GetFileNameWithoutExtension(path ?? "diagramma") + ".vsdx", [".vsdx", ".mmd", ".sdi"]);
                        if (path is null) return false;
                    }
                    var target = path!;
                    var targetExt = FileFormats.ExtensionOf(target);
                    var bytes = await Task.Run(() => snapshot(targetExt));
                    await Task.Run(() => DocumentIO.WriteFile(target, bytes));
                    break;
                }
                case OfficeModule.Project:
                {
                    if (session.Document is not Stilo.Office.Project.ProjectPlan plan) return false;
                    bool reuse = !forceSaveAs && path is not null && ext == Stilo.Office.Project.ProjectFile.Extension;
                    if (!reuse)
                    {
                        path = await PickSaveFileAsync(
                            (string.IsNullOrWhiteSpace(plan.Name) ? "project" : plan.Name) + Stilo.Office.Project.ProjectFile.Extension, [Stilo.Office.Project.ProjectFile.Extension]);
                        if (path is null) return false;
                    }
                    var target = path!;
                    await Task.Run(() => Stilo.Office.Project.ProjectFile.Save(plan, target));
                    break;
                }
                case OfficeModule.Images:
                {
                    if (session.Document is not ImageDoc imageDoc) return false;
                    bool reuse = !forceSaveAs && path is not null && ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".tif" or ".tiff" or ".psd" or ".sip";
                    if (!reuse)
                    {
                        path = await PickSaveFileAsync(
                            Path.GetFileNameWithoutExtension(path ?? session.Title) + ".png", ImageIO.SaveExtensions);
                        if (path is null) return false;
                    }
                    var target = path!;
                    await Task.Run(() => ImageIO.Save(imageDoc, target));
                    break;
                }
                default:
                    return false;
            }

            session.Path = path;
            session.Title = Path.GetFileName(path!);
            session.IsDirty = false;
            OfficeRecents.Add(path!);
            _state.NotifyChanged();
            Console.WriteLine("[Stilo.Office] Salvato " + path);
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[Stilo.Office] Salvataggio fallito: " + ex.Message);
            return false;   // la tab resta aperta
        }
    }

    private void OnRailHomeClick(object? sender, RoutedEventArgs e) { Home.ShowTemplates(); _state.ShowHome(); }

    private void OnRailModuleClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: string name }) return;
        if (Enum.TryParse<OfficeModule>(name, out var module)) _state.ActivateOrCreate(module);
    }

    private void OnTabPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // Il pulsante di chiusura gestisce da solo il click: non deve anche attivare la tab.
        if (e.Source is Control { Name: "TabClose" }) return;
        if (sender is Border { DataContext: OfficeSession session }) _state.Activate(session);
    }

    // ── Dialoghi nativi usati dal lato Blazor (NativeBridge) ──────────────────────────────

    private async Task<string?> PickOpenFileAsync(string[] extensions)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("dlg.open.title"),
            AllowMultiple = false,
            FileTypeFilter = [FilterOf(extensions), FilePickerFileTypes.All],
        });
        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (path is not null) OfficeRecents.Add(path);
        return path;
    }

    private async Task<string?> PickSaveFileAsync(string suggestedName, string[] extensions)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T("dlg.save.title"),
            SuggestedFileName = Path.GetFileNameWithoutExtension(suggestedName),
            DefaultExtension = extensions.FirstOrDefault()?.TrimStart('.'),
            FileTypeChoices = [FilterOf(extensions)],
        });
        var path = file?.TryGetLocalPath();
        if (path is not null) OfficeRecents.Add(path);
        return path;
    }

    private static FilePickerFileType FilterOf(string[] extensions) => new(Loc.T("filter.stilo"))
    {
        Patterns = extensions.Select(e => "*" + e).ToArray(),
    };

    // ── Aggiornamento della chrome ─────────────────────────────────────────────────────────

    private WindowState _stateBeforeFullscreen = WindowState.Normal;

    /// <summary>Pieno schermo richiesto da un componente (es. «Presenta»): finestra a tutto schermo e chrome nascosta.</summary>
    private void OnFullscreenRequested(bool on)
    {
        TopBar.IsVisible = !on;
        RailBar.IsVisible = !on;
        TabBar.MaxHeight = on ? 0 : double.PositiveInfinity;
        if (on)
        {
            if (WindowState != WindowState.FullScreen) _stateBeforeFullscreen = WindowState;
            WindowState = WindowState.FullScreen;
        }
        else if (WindowState == WindowState.FullScreen)
        {
            WindowState = _stateBeforeFullscreen;
        }
    }

    // ── Moduli nativi (Immagini) ─────────────────────────────────────────────────────────

    private readonly Dictionary<Guid, ImageEditorView> _imageEditors = new();
    private Calendar.CalendarView? _calendar;
    private readonly Dictionary<Guid, Project.ProjectView> _projects = new();
    private readonly Dictionary<Guid, Project.ProjectWizard> _projectWizards = new();

    /// <summary>Mostra l'editor della sessione Immagini attiva (creato al primo uso) e libera quelli delle sessioni chiuse.</summary>
    private void RefreshNativeHost(OfficeSession? active)
    {
        foreach (var id in _imageEditors.Keys.Where(k => _state.Sessions.All(s => s.Id != k)).ToList())
            _imageEditors.Remove(id);
        foreach (var id in _projects.Keys.Where(k => _state.Sessions.All(s => s.Id != k)).ToList())
            _projects.Remove(id);
        foreach (var id in _projectWizards.Keys.Where(k => _state.Sessions.All(s => s.Id != k)).ToList())
            _projectWizards.Remove(id);

        if (active?.Module == OfficeModule.Calendar)
        {
            _calendar ??= new Calendar.CalendarView();
            NativeHost.Child = _calendar;
            return;
        }

        if (active?.Module == OfficeModule.Project)
        {
            if (!_projects.TryGetValue(active.Id, out var pv))
            {
                // a new project starts with the wizard; the plan exists only once the user has answered it
                if (active.Document is null && active.Path is null)
                {
                    if (!_projectWizards.TryGetValue(active.Id, out var wiz))
                    {
                        wiz = new Project.ProjectWizard();
                        var session = active;
                        wiz.Created += o =>
                        {
                            session.Document = Stilo.Office.Project.ProjectTemplates.Create(o, k => Loc.T("prj." + k));
                            session.Title = o.Name;
                            session.IsDirty = true;
                            _projectWizards.Remove(session.Id);
                            _state.NotifyChanged();
                        };
                        _projectWizards[active.Id] = wiz;
                    }
                    NativeHost.Child = wiz;
                    return;
                }
                try
                {
                    var plan = active.Document as Stilo.Office.Project.ProjectPlan
                               ?? Stilo.Office.Project.ProjectFile.Load(active.Path!);
                    active.Document = plan;
                    pv = new Project.ProjectView(plan);
                    pv.Modified += () => active.IsDirty = true;
                    _projects[active.Id] = pv;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("[Stilo.Office] Apertura progetto fallita: " + ex);
                    var name = active.Path is { } fp ? System.IO.Path.GetFileName(fp) : active.Title;
                    Dispatcher.UIThread.Post(async () =>
                    {
                        _state.Close(active);
                        await new ErrorWindow(Loc.T("prj.open.err.title"), string.Format(Loc.T("prj.open.err.head"), name), ex.Message).ShowDialog(this);
                    });
                    return;
                }
            }
            NativeHost.Child = pv;
            return;
        }

        if (active?.Module != OfficeModule.Images)
        {
            NativeHost.Child = null;
            return;
        }

        if (!_imageEditors.TryGetValue(active.Id, out var editor))
        {
            try
            {
                var doc = active.Document as ImageDoc
                          ?? (active.Path is { } p ? ImageIO.Load(p) : new ImageDoc(1280, 720, transparent: false));
                active.Document = doc;
                editor = new ImageEditorView(doc);
                editor.DocumentModified += () => active.IsDirty = true;
                _imageEditors[active.Id] = editor;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[Stilo.Office] Apertura immagine fallita: " + ex);
                var name = active.Path is { } fp ? System.IO.Path.GetFileName(fp) : active.Title;
                Dispatcher.UIThread.Post(async () =>
                {
                    _state.Close(active);
                    await new ErrorWindow(Loc.T("img.open.err.title"), string.Format(Loc.T("img.open.err.head"), name), ex.Message).ShowDialog(this);
                });
                return;
            }
        }
        NativeHost.Child = editor;
    }

    private void OnShellChanged() => Dispatcher.UIThread.Post(RefreshChrome);

    private void RefreshChrome()
    {
        var active = _state.ActiveSession;

        RailHome.Classes.Set("active", active is null);
        RailWriter.Classes.Set("active", active?.Module == OfficeModule.Writer);
        RailCalc.Classes.Set("active", active?.Module == OfficeModule.Calc);
        RailPresentations.Classes.Set("active", active?.Module == OfficeModule.Presentations);
        RailPdf.Classes.Set("active", active?.Module == OfficeModule.Pdf);
        RailDiagrams.Classes.Set("active", active?.Module == OfficeModule.Diagrams);
        RailImages.Classes.Set("active", active?.Module == OfficeModule.Images);
        RailCalendar.Classes.Set("active", active?.Module == OfficeModule.Calendar);
        RailProject.Classes.Set("active", active?.Module == OfficeModule.Project);
        RefreshNativeHost(active);

        Title = active is null ? "Stilo Office" : active.Title + " — Stilo Office";
    }

    // ── Geometria / avvio host ────────────────────────────────────────────────────────────

    private void FitToWorkingArea()
    {
        // Adatta la finestra all'area di lavoro: ad alti DPI (es. 125%) 1360x860 DIP
        // eccedono lo schermo e la parte bassa (statusbar del modulo) resta fuori.
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is null) return;

        double scale = screen.Scaling;                 // fisico -> DIP
        var wa = screen.WorkingArea;                   // PixelRect (pixel fisici)
        double waW = wa.Width / scale;
        double waH = wa.Height / scale;

        Width = Math.Min(Width, waW);
        Height = Math.Min(Height, waH);
        Position = new PixelPoint(
            wa.X + (int)((wa.Width - Width * scale) / 2),
            wa.Y + (int)((wa.Height - Height * scale) / 2));
    }

    private async Task WaitForAdapterAsync(TimeSpan timeout)
    {
        if (WebView.AdapterInfo is not null) return;

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<WebViewAdapterEventArgs>? handler = null;
        handler = (_, _) =>
        {
            WebView.AdapterCreated -= handler;
            tcs.TrySetResult();
        };
        WebView.AdapterCreated += handler;
        try
        {
            await Task.WhenAny(tcs.Task, Task.Delay(timeout));
        }
        finally
        {
            WebView.AdapterCreated -= handler;
        }
    }

    private bool _allowClose;

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // Se ci sono modifiche non salvate, la chiusura va confermata per ogni tab:
        // la richiesta è asincrona, quindi si annulla la chiusura e la si ripete dopo.
        if (!_allowClose && _state.Sessions.Any(s => s.IsDirty))
        {
            e.Cancel = true;
            base.OnClosing(e);
            _ = ConfirmCloseAllAsync();
            return;
        }

        Cleanup();
        base.OnClosing(e);
    }

    private async Task ConfirmCloseAllAsync()
    {
        foreach (var session in _state.Sessions.Where(s => s.IsDirty).ToList())
        {
            if (!await ConfirmCloseAsync(session)) return;   // Annulla: la finestra resta aperta
        }

        _allowClose = true;
        Close();
    }

    private void Cleanup()
    {
        _state.Changed -= OnShellChanged;
        _state.FullscreenRequested -= OnFullscreenRequested;
        OfficeRecents.Changed -= OnRecentsChanged;
        Loc.Instance.Changed -= OnLanguageChanged;
        NativeBridge.OpenFile = null;
        NativeBridge.SaveFile = null;
        Stilo.Office.Core.Calendar.ReminderService.Instance.Due -= Calendar.ReminderPopup.Show;
        Stilo.Office.Core.Calendar.ReminderService.Instance.Dispose();
        Calendar.CalActions.OpenInApp = null;
        _host?.Stop();
    }
}
