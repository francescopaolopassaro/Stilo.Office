using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Stilo.Office.Core;
using Stilo.Office.Core.Calendar;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Modulo Project nativo: tabella delle attività e diagramma di Gantt con percorso critico.</summary>
public sealed partial class ProjectView : UserControl
{
    private readonly ProjectPlan _plan;
    private readonly TimeScale _scale = new() { DayW = 24 };
    private readonly TaskGridControl _grid = new();
    private readonly GridHeaderControl _gridHeader = new();
    private readonly TimelineControl _timeline = new();
    private readonly RulerControl _ruler = new();
    private readonly TranslateTransform _rulerShift = new(), _headShift = new();
    private readonly ScrollViewer _leftScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly ScrollViewer _rightScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly ColumnDefinition _leftCol = new(), _rightCol = new(1, GridUnitType.Star);
    private readonly Grid _headerRow = new(), _bodyRow = new();
    private readonly Border _rulerHost = new() { ClipToBounds = true };
    private readonly Border _headHost = new() { ClipToBounds = true };
    private readonly TextBox _title = new();
    private readonly TextBlock _dates = new() { FontSize = 12, Foreground = PUi.Muted };
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = PUi.Muted, VerticalAlignment = VerticalAlignment.Center };
    private enum Mode { Grid, Gantt, Board, Team, Planning, Costs, Dashboard, Timesheet, Docs, Network }
    private readonly Button _tabGrid = new(), _tabGantt = new(), _tabBoard = new(), _tabTeam = new(), _tabPlanning = new(), _tabCosts = new(), _tabDash = new(), _tabDocs = new(), _tabNet = new();
    private readonly NetworkControl _network = new();
    private readonly ScrollViewer _netScroll = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    private DocsView _docs = null!;
    private PlanningView _planning = null!;
    private CostsView _costs = null!;
    private DashboardView _dash = null!;
    private TimesheetView? _ts;
    private Grid _rootGrid = null!;
    private readonly BoardControl _board = new();
    private readonly ScrollViewer _boardScroll = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    private TeamView _team = null!;
    private Panel _tools = null!;
    private readonly ToggleButton _critical = new();
    private readonly Slider _zoom = new() { Minimum = 6, Maximum = 56, Value = 24, Width = 150, VerticalAlignment = VerticalAlignment.Center };
    private bool _syncing, _ganttMode = true;
    private Mode _mode = Mode.Gantt;
    private int _selectedId;
    private List<ProjectTask> _rows = new();

    public event Action? Modified;

    public ProjectPlan Plan => _plan;

    public ProjectView(ProjectPlan plan)
    {
        _plan = plan;
        Focusable = true;
        PUi.ApplyAccent(this);
        Content = Build();
        WireEvents();
        Refresh(scrollToToday: true);
    }

    // ── costruzione ────────────────────────────────────────────────────────────────────────

    private Control Build()
    {
        var root = new Grid { Background = PUi.Bg, RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*") };
        _rootGrid = root;

        // barra verde
        var bar = new Border { Background = PUi.Accent, Height = 44, Padding = new Thickness(18, 0) };
        var barRow = new DockPanel { LastChildFill = false };
        var brand = new TextBlock { Text = Loc.T("mod.project"), Foreground = Brushes.White, FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(brand, Dock.Left);
        barRow.Children.Add(brand);
        var zoomBox = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        zoomBox.Children.Add(new TextBlock { Text = Loc.T("prj.zoom"), Foreground = Brushes.White, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        zoomBox.Children.Add(_zoom);
        var today = new Button { Content = Loc.T("prj.today"), Foreground = Brushes.White, Background = Brushes.Transparent, BorderBrush = PUi.Br("#FFFFFF", 0.6), Padding = new Thickness(10, 3) };
        today.Click += (_, _) => ScrollToToday();
        zoomBox.Children.Add(today);
        var export = new Button { Content = Loc.T("prj.export.excel"), Foreground = Brushes.White, Background = Brushes.Transparent, BorderBrush = PUi.Br("#FFFFFF", 0.6), Padding = new Thickness(10, 3) };
        export.Click += (_, _) => ExportExcel();
        zoomBox.Children.Add(export);
        var lvl = new Button { Content = Loc.T("prj.level.button"), Foreground = Brushes.White, Background = Brushes.Transparent, BorderBrush = PUi.Br("#FFFFFF", 0.6), Padding = new Thickness(10, 3) };
        var lvlMenu = new MenuFlyout();
        var miLvl = new MenuItem { Header = Loc.T("prj.level.run") };
        miLvl.Click += (_, _) =>
        {
            var r = Leveling.Run(_plan);
            Changed(false);
            SetStatus(r.DelayedTasks == 0 ? Loc.T("prj.level.none") : Loc.T("prj.level.done", r.DelayedTasks, r.AddedDays.ToString("0.##"), r.NewFinish.ToString("d"), r.RemainingOverloads), error: r.RemainingOverloads > 0);
        };
        var miClr = new MenuItem { Header = Loc.T("prj.level.clear") };
        miClr.Click += (_, _) => { Leveling.Clear(_plan); Changed(false); SetStatus(Loc.T("prj.level.cleared"), error: false); };
        lvlMenu.Items.Add(miLvl); lvlMenu.Items.Add(miClr);
        lvl.Flyout = lvlMenu;
        zoomBox.Children.Add(lvl);
        var exch = new Button { Content = Loc.T("prj.exchange.button"), Foreground = Brushes.White, Background = Brushes.Transparent, BorderBrush = PUi.Br("#FFFFFF", 0.6), Padding = new Thickness(10, 3) };
        var exMenu = new MenuFlyout();
        var miExp = new MenuItem { Header = Loc.T("prj.exchange.export") }; miExp.Click += (_, _) => ExportMsProject();
        var miImp = new MenuItem { Header = Loc.T("prj.exchange.import") }; miImp.Click += (_, _) => ImportMsProject();
        exMenu.Items.Add(miExp); exMenu.Items.Add(miImp);
        ExtendExchangeMenu(exMenu);
        exch.Flyout = exMenu;
        zoomBox.Children.Add(BaselineButton());
        zoomBox.Children.Add(exch);
        var devops = new Button { Content = Loc.T("prj.devops.button"), Foreground = Brushes.White, Background = Brushes.Transparent, BorderBrush = PUi.Br("#FFFFFF", 0.6), Padding = new Thickness(10, 3) };
        devops.Click += async (_, _) =>
        {
            var w = new DevOpsWindow(_plan);
            w.Applied += () => { Changed(); };
            await PTable.Show(this, w);
            ReloadPanels();
        };
        zoomBox.Children.Add(devops);

        // tutto tranne zoom e "Oggi" va nel menu Altro
        var more = new Button { Content = Loc.T("prj.more") + " ▾", Foreground = Brushes.White, Background = Brushes.Transparent, BorderBrush = PUi.Br("#FFFFFF", 0.6), Padding = new Thickness(10, 3) };
        var moreFly = new MenuFlyout();
        foreach (var (btn, key) in new[] { (export, "prj.export.excel"), (lvl, "prj.level.button"), (zoomBox.Children.OfType<Button>().First(b => b.Content as string == Loc.T("prj.base.button")), "prj.base.button"), (exch, "prj.exchange.button"), (devops, "prj.devops.button") })
        {
            var mi = new MenuItem { Header = Loc.T(key) };
            if (btn.Flyout is MenuFlyout f) { foreach (var it in f.Items.Cast<object>().ToList()) { f.Items.Remove(it); mi.Items.Add(it); } }
            else { var b2 = btn; mi.Click += (_, _) => b2.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); }
            moreFly.Items.Add(mi);
            zoomBox.Children.Remove(btn);
        }
        more.Flyout = moreFly;
        zoomBox.Children.Add(more);
        // il cursore dello zoom è bianco: il verde dell'accento si perdeva sulla barra verde
        foreach (var k in new[] { "SliderThumbBackground", "SliderThumbBackgroundPointerOver", "SliderThumbBackgroundPressed" }) _zoom.Resources[k] = Brushes.White;
        foreach (var k in new[] { "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed" }) _zoom.Resources[k] = PUi.Br("#FFFFFF", 0.85);
        foreach (var k in new[] { "SliderTrackFill", "SliderTrackFillPointerOver" }) _zoom.Resources[k] = PUi.Br("#FFFFFF", 0.35);
        DockPanel.SetDock(zoomBox, Dock.Right);
        barRow.Children.Add(zoomBox);
        bar.Child = barRow;
        root.Children.Add(bar);

        // titolo e schede
        var head = new Grid { Margin = new Thickness(22, 14, 22, 4), ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        _title.FontSize = 24; _title.FontWeight = FontWeight.SemiBold; _title.BorderThickness = new Thickness(0); _title.Background = Brushes.Transparent;
        _title.Padding = new Thickness(0); _title.Foreground = PUi.Ink; _title.Text = _plan.Name;
        var titleBox = new StackPanel { Spacing = 2, Children = { _title, _dates } };
        head.Children.Add(titleBox);
        _tabGrid.Content = Loc.T("prj.tab.grid"); _tabGantt.Content = Loc.T("prj.tab.gantt");
        _tabBoard.Content = Loc.T("prj.tab.board"); _tabTeam.Content = Loc.T("prj.tab.team");
        _tabPlanning.Content = Loc.T("prj.tab.planning"); _tabCosts.Content = Loc.T("prj.tab.costs"); _tabDash.Content = Loc.T("prj.tab.dashboard"); _tabDocs.Content = Loc.T("prj.tab.docs"); _tabNet.Content = Loc.T("prj.tab.network");
        foreach (var t in new[] { _tabNet, _tabGrid, _tabGantt, _tabBoard, _tabTeam, _tabPlanning, _tabCosts, _tabDocs, _tabDash }) { t.Padding = new Thickness(11, 6); t.FontSize = 14; t.Background = Brushes.Transparent; t.BorderThickness = new Thickness(0, 0, 0, 2); }
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Bottom, Children = { _tabGrid, _tabBoard, _tabGantt, _tabNet, _tabTeam, _tabPlanning, _tabCosts, _tabDocs, _tabDash } };
        Grid.SetColumn(tabs, 1); head.Children.Add(tabs);
        Grid.SetRow(head, 1); root.Children.Add(head);

        // barra degli strumenti
        var tools = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(22, 4, 22, 8) };
        tools.Children.Add(Tool("prj.add", () => AddTask(false)));
        tools.Children.Add(Tool("prj.addMilestone", () => AddTask(true)));
        tools.Children.Add(Tool("prj.indent", () => Indent(1)));
        tools.Children.Add(Tool("prj.outdent", () => Indent(-1)));
        tools.Children.Add(Tool("prj.up", () => Move(-1)));
        tools.Children.Add(Tool("prj.down", () => Move(1)));
        tools.Children.Add(Tool("prj.delete", DeleteSelected));
        tools.Children.Add(Tool("prj.toCalendar", SendToCalendar));
        _critical.Content = Loc.T("prj.critical"); _critical.Padding = new Thickness(10, 4);
        tools.Children.Add(_critical);
        AddFilterTools(tools);
        tools.Children.Add(_status);
        foreach (var c in tools.Children.OfType<Control>()) c.Margin = new Thickness(0, 2, 6, 2);
        _tools = tools;
        Grid.SetRow(tools, 2); root.Children.Add(tools);

        // intestazioni
        _headHost.Child = _gridHeader; _gridHeader.RenderTransform = _headShift;
        _rulerHost.Child = _ruler; _ruler.RenderTransform = _rulerShift;
        _headerRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        _headerRow.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        Grid.SetColumn(_rulerHost, 1);
        _headerRow.Children.Add(_headHost); _headerRow.Children.Add(_rulerHost);
        Grid.SetRow(_headerRow, 3); root.Children.Add(_headerRow);

        // corpo
        _leftScroll.Content = _grid;
        _rightScroll.Content = _timeline;
        _bodyRow.ColumnDefinitions.Add(_leftCol);
        _bodyRow.ColumnDefinitions.Add(_rightCol);
        Grid.SetColumn(_rightScroll, 1);
        _bodyRow.Children.Add(_leftScroll); _bodyRow.Children.Add(_rightScroll);
        Grid.SetRow(_bodyRow, 4); root.Children.Add(_bodyRow);

        _network.Plan = _plan; _netScroll.Content = _network;
        Grid.SetRow(_netScroll, 3); Grid.SetRowSpan(_netScroll, 2); root.Children.Add(_netScroll);
        _board.Plan = _plan;
        _boardScroll.Content = _board;
        Grid.SetRow(_boardScroll, 3); Grid.SetRowSpan(_boardScroll, 2); root.Children.Add(_boardScroll);
        _team = new TeamView(_plan);
        Grid.SetRow(_team, 3); Grid.SetRowSpan(_team, 2); root.Children.Add(_team);
        _planning = new PlanningView(_plan); _costs = new CostsView(_plan); _dash = new DashboardView(_plan); _docs = new DocsView(_plan);
        foreach (var v in new Control[] { _planning, _costs, _dash, _docs }) { Grid.SetRow(v, 3); Grid.SetRowSpan(v, 2); root.Children.Add(v); }
        _grid.Plan = _plan; _timeline.Plan = _plan; _timeline.Scale = _scale; _ruler.Scale = _scale;
        ApplyMode();
        return root;
    }

    private static Button Tool(string key, Action click)
    {
        var b = new Button { Content = Loc.T(key), Padding = new Thickness(10, 4), Background = PUi.HeaderBg, BorderBrush = PUi.Line };
        b.Click += (_, _) => click();
        return b;
    }

    private void WireEvents()
    {
        _tabGrid.Click += (_, _) => SetMode(Mode.Grid);
        _tabGantt.Click += (_, _) => SetMode(Mode.Gantt);
        _tabBoard.Click += (_, _) => SetMode(Mode.Board);
        _tabTeam.Click += (_, _) => SetMode(Mode.Team);
        _board.CardSelected += Select;
        _board.CardOpened += Edit;
        _board.CardMoved += (t, st) => { ProjectPlan.SetStatus(t, st); Changed(false); };
        _team.Changed += () => Changed(false);
        _team.PersonOpened += OpenTimesheet;
        _planning.Changed += () => Changed(false);
        _planning.Notice += m => SetStatus(m, error: false);
        _costs.Changed += () => Changed(false);
        _tabPlanning.Click += (_, _) => SetMode(Mode.Planning);
        _tabCosts.Click += (_, _) => SetMode(Mode.Costs);
        _tabDash.Click += (_, _) => SetMode(Mode.Dashboard);
        _tabDocs.Click += (_, _) => SetMode(Mode.Docs);
        _tabNet.Click += (_, _) => SetMode(Mode.Network);
        _docs.Changed += () => Changed(false);
        _docs.Notice += m => SetStatus(m, error: false);
        _critical.IsCheckedChanged += (_, _) => { _timeline.ShowCritical = _critical.IsChecked == true; _timeline.InvalidateVisual(); };
        _zoom.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) { _scale.DayW = _zoom.Value; Relayout(); } };
        _title.LostFocus += (_, _) => { if (_title.Text != _plan.Name) { _plan.Name = _title.Text ?? ""; Modified?.Invoke(); } };

        _grid.RowSelected += Select; _timeline.RowSelected += Select;
        _grid.RowOpened += Edit; _timeline.RowOpened += Edit;
        _grid.ToggleDone += ToggleDone;
        _grid.ToggleCollapse += t => { t.IsCollapsed = !t.IsCollapsed; Changed(false); };

        _leftScroll.ScrollChanged += (_, _) =>
        {
            _headShift.X = -_leftScroll.Offset.X;
            if (_syncing) return;
            _syncing = true; _rightScroll.Offset = new Vector(_rightScroll.Offset.X, _leftScroll.Offset.Y); _syncing = false;
        };
        _rightScroll.ScrollChanged += (_, _) =>
        {
            _rulerShift.X = -_rightScroll.Offset.X;
            if (_syncing) return;
            _syncing = true; _leftScroll.Offset = new Vector(_leftScroll.Offset.X, _rightScroll.Offset.Y); _syncing = false;
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete) { DeleteSelected(); e.Handled = true; }
            else if (e.Key == Key.Insert) { AddTask(false); e.Handled = true; }
        };
    }

    private void ReloadPanels()
    {
        switch (_mode)
        {
            case Mode.Team: _team.Reload(); break;
            case Mode.Planning: _planning.Reload(); break;
            case Mode.Costs: _costs.Reload(); break;
            case Mode.Dashboard: _dash.Reload(); break;
            case Mode.Docs: _docs.Reload(); break;
        }
    }

    /// <summary>Esporta il piano come XML di Microsoft Project (MSPDI), che leggono Project, Project Online, ProjectLibre e GanttProject.</summary>
    private async void ExportMsProject()
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            SuggestedFileName = _plan.Name + ".xml", DefaultExtension = "xml",
            FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("Microsoft Project XML") { Patterns = ["*.xml"] }],
        });
        if (file == null) return;
        try
        {
            using var veil = StiloBusy.Show(this, Loc.T("prj.busy.export"));
            var xml = await Task.Run(() => MsProjectXml.Export(_plan));
            await using var s = await file.OpenWriteAsync();
            s.SetLength(0);
            await s.WriteAsync(new System.Text.UTF8Encoding(false).GetBytes(xml));
            SetStatus(Loc.T("prj.export.done", file.Name), error: false);
        }
        catch (Exception ex) { SetStatus(Loc.T("prj.export.err", ex.Message), error: true); }
    }

    private async void ImportMsProject() { var r = await ProjectImport.RunAsync(this); if (r != null) SetStatus(r.Value.Message, r.Value.Error); }

    /// <summary>Esporta il progetto in un file Excel (.xlsx) nella lingua dell'interfaccia.</summary>
    private async void ExportExcel()
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            SuggestedFileName = (string.IsNullOrWhiteSpace(_plan.Name) ? "project" : _plan.Name) + ".xlsx",
            DefaultExtension = "xlsx",
            FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("Excel") { Patterns = ["*.xlsx"] }],
        });
        if (file == null) return;
        try
        {
            using var veil = StiloBusy.Show(this, Loc.T("prj.busy.export"));
            var bytes = await Task.Run(() => ExcelExport.ToBytes(_plan, k => Loc.T("prj." + k)));
            await using var s = await file.OpenWriteAsync();
            s.SetLength(0);
            await s.WriteAsync(bytes);
            SetStatus(Loc.T("prj.export.done", file.Name), error: false);
        }
        catch (Exception ex) { SetStatus(Loc.T("prj.export.err", ex.Message), error: true); }
    }

    /// <summary>Apre il consuntivo mensile della persona (si torna al Team con «Indietro»).</summary>
    private void OpenTimesheet(ProjectResource r)
    {
        if (_ts != null) _rootGrid.Children.Remove(_ts);
        _ts = new TimesheetView(_plan, r);
        _ts.Back += () => SetMode(Mode.Team);
        _ts.Changed += () => Modified?.Invoke();
        _ts.Notice += m => SetStatus(m, error: false);
        Grid.SetRow(_ts, 3); Grid.SetRowSpan(_ts, 2);
        _rootGrid.Children.Add(_ts);
        SetMode(Mode.Timesheet);
    }

    private void SetMode(Mode m) { _mode = m; _ganttMode = m == Mode.Gantt; ApplyMode(); }

    private void ApplyMode()
    {
        _ganttMode = _mode == Mode.Gantt;
        var tasksView = _mode is Mode.Grid or Mode.Gantt;
        _boardScroll.IsVisible = _mode == Mode.Board; _netScroll.IsVisible = _mode == Mode.Network;
        _team.IsVisible = _mode == Mode.Team;
        if (_ts != null) _ts.IsVisible = _mode == Mode.Timesheet;
        _planning.IsVisible = _mode == Mode.Planning; _costs.IsVisible = _mode == Mode.Costs; _dash.IsVisible = _mode == Mode.Dashboard; _docs.IsVisible = _mode == Mode.Docs;
        _tools.IsVisible = _mode is Mode.Grid or Mode.Gantt or Mode.Board or Mode.Network;
        _headerRow.IsVisible = tasksView; _bodyRow.IsVisible = tasksView;
        foreach (var (b, m) in new[] { (_tabGrid, Mode.Grid), (_tabBoard, Mode.Board), (_tabGantt, Mode.Gantt), (_tabNet, Mode.Network), (_tabTeam, Mode.Team), (_tabPlanning, Mode.Planning), (_tabCosts, Mode.Costs), (_tabDocs, Mode.Docs), (_tabDash, Mode.Dashboard) })
        {
            var on = _mode == m || (_mode == Mode.Timesheet && m == Mode.Team);
            b.BorderBrush = on ? PUi.Accent : Brushes.Transparent;
            b.Foreground = on ? PUi.Ink : PUi.Muted;
            b.FontWeight = on ? FontWeight.SemiBold : FontWeight.Normal;
        }
        ReloadPanels();
        _board.InvalidateMeasure(); _board.InvalidateVisual();

        _rightScroll.IsVisible = _ganttMode; _rulerHost.IsVisible = _ganttMode;
        _zoom.IsEnabled = _ganttMode; _critical.IsEnabled = _ganttMode;
        _leftCol.Width = _ganttMode ? new GridLength(Math.Min(TaskGridControl.TotalWidth, 560)) : new GridLength(1, GridUnitType.Star);
        _rightCol.Width = _ganttMode ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        _headerRow.ColumnDefinitions[0].Width = _ganttMode ? new GridLength(Math.Min(TaskGridControl.TotalWidth, 560)) : new GridLength(1, GridUnitType.Star);
        _headerRow.ColumnDefinitions[1].Width = _ganttMode ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
    }

    // ── dati e disposizione ────────────────────────────────────────────────────────────────

    private void Refresh(bool scrollToToday = false)
    {
        var res = _plan.Schedule();
        _rows = res.Success ? Filtered(_plan.VisibleTasks()) : _plan.Tasks.ToList();
        _grid.Rows = _rows; _timeline.Rows = _rows;
        _board.Allow = _filter.Def.IsEmpty ? null : t => Filtered([t]).Any(x => x.Id == t.Id);
        _network.Tasks = _rows; _network.SelectedId = _selectedId; _network.InvalidateMeasure(); _network.InvalidateVisual();
        _grid.SelectedId = _timeline.SelectedId = _board.SelectedId = _selectedId;
        _board.InvalidateMeasure(); _board.InvalidateVisual();
        ReloadPanels();

        if (res.Success && _plan.Tasks.Count > 0)
        {
            var min = res.Start;
            var origin = min.AddDays(-7);
            origin = origin.AddDays(-(((int)origin.DayOfWeek + 6) % 7));
            _scale.Origin = origin;
            _scale.Days = Math.Max(60, (int)(res.Finish - origin).TotalDays + 60);
            _dates.Text = PUi.Date(res.Start) + " – " + PUi.Date(res.Finish);
            var critical = _plan.Tasks.Count(t => !t.IsSummary && t.IsCritical);
            _status.Text = Loc.T("prj.summary", _plan.Tasks.Count, critical);
            _status.Foreground = PUi.Muted;
        }
        else if (!res.Success)
        {
            var e = res.Errors[0];
            _status.Text = e.StartsWith("Circular", StringComparison.Ordinal) ? Loc.T("prj.err.cycle") : Loc.T("prj.err.link");
            _status.Foreground = PUi.Crit;
        }
        else _dates.Text = "";
        Relayout();
        if (scrollToToday) Dispatcher.UIThread.Post(ScrollToToday, DispatcherPriority.Loaded);
    }

    private void Relayout()
    {
        _grid.InvalidateMeasure(); _grid.InvalidateVisual();
        _timeline.InvalidateMeasure(); _timeline.InvalidateVisual();
        _ruler.InvalidateMeasure(); _ruler.InvalidateVisual();
        _gridHeader.InvalidateVisual();
    }

    private void ScrollToToday()
    {
        var x = _scale.X(DateTime.Today) - _rightScroll.Viewport.Width / 3;
        _rightScroll.Offset = new Vector(Math.Max(0, x), _rightScroll.Offset.Y);
    }

    /// <summary>Dopo una modifica: ricalcola, aggiorna la vista e segnala il documento come modificato.</summary>
    private void Changed(bool structural = true)
    {
        if (structural) _plan.Renumber();
        Refresh();
        Modified?.Invoke();
    }

    // ── selezione e comandi ────────────────────────────────────────────────────────────────

    private void Select(ProjectTask t)
    {
        _selectedId = t.Id;
        _grid.SelectedId = _timeline.SelectedId = _board.SelectedId = t.Id;
        _board.InvalidateVisual();
        Relayout();
        Focus();
    }

    private ProjectTask? Selected => _plan.Find(_selectedId);

    private async void Edit(ProjectTask t)
    {
        var w = new TaskEditorWindow(_plan, t);
        if (TopLevel.GetTopLevel(this) is Window owner && await w.ShowDialog<bool>(owner)) Changed();
    }

    /// <summary>Riporta l'attività selezionata sul Calendario come evento a giornata intera con promemoria (aggiorna l'evento se già creato).</summary>
    private async void SendToCalendar()
    {
        if (Selected is not { } t) { SetStatus(Loc.T("prj.toCalendar.pick"), error: true); return; }
        var store = CalendarStore.Instance;
        var existing = t.CalendarId is { } id ? store.FindEvent(id) : null;
        var w = new CalendarSendWindow(t.Name, existing != null);
        if (TopLevel.GetTopLevel(this) is not Window owner || !await w.ShowDialog<bool>(owner)) return;

        var e = existing ?? new CalendarEntry();
        e.Title = t.Name;
        e.Notes = Loc.T("prj.toCalendar.notes", _plan.Name, t.Wbs);
        e.AllDay = true;
        e.Start = t.Start.Date;
        e.End = t.Finish.Date;
        e.Color = "#5BA36B";
        e.Reminders = w.Minutes is { } m ? [m] : [];
        store.Save(e);
        if (t.CalendarId != e.Id) { t.CalendarId = e.Id; Modified?.Invoke(); }
        SetStatus(Loc.T("prj.toCalendar.done", t.Name), error: false);
    }

    private void SetStatus(string text, bool error)
    {
        _status.Text = text;
        _status.Foreground = error ? PUi.Crit : PUi.Muted;
    }

    private void ToggleDone(ProjectTask t)
    {
        var done = t.IsComplete;
        if (t.IsSummary)
        {
            var i = _plan.Tasks.IndexOf(t);
            for (var k = i + 1; k <= _plan.SubtreeEnd(i); k++) if (!_plan.Tasks[k].IsSummary) _plan.Tasks[k].PercentComplete = done ? 0 : 100;
        }
        else t.PercentComplete = done ? 0 : 100;
        Select(t);
        Changed(false);
    }

    private void AddTask(bool milestone)
    {
        var sel = Selected;
        var index = sel == null ? _plan.Tasks.Count : _plan.SubtreeEnd(_plan.Tasks.IndexOf(sel)) + 1;
        var t = new ProjectTask { Id = _plan.Tasks.Count == 0 ? 1 : _plan.Tasks.Max(x => x.Id) + 1, Name = Loc.T(milestone ? "prj.newMilestone" : "prj.newTask"), DurationDays = milestone ? 0 : 1, OutlineLevel = sel?.OutlineLevel ?? 1 };
        _plan.Tasks.Insert(index, t);
        _plan.Renumber();
        _selectedId = t.Id;
        Changed(false);
    }

    private void DeleteSelected()
    {
        if (Selected is not { } sel) return;
        var i = _plan.Tasks.IndexOf(sel);
        var end = _plan.SubtreeEnd(i);
        _plan.Tasks.RemoveRange(i, end - i + 1);
        _selectedId = _plan.Tasks.Count == 0 ? 0 : _plan.Tasks[Math.Min(i, _plan.Tasks.Count - 1)].Id;
        _plan.Renumber();
        if (_plan.Tasks.Count > 0) _selectedId = _plan.Tasks[Math.Min(i, _plan.Tasks.Count - 1)].Id;
        Changed(false);
    }

    private void Indent(int delta)
    {
        if (Selected is not { } sel) return;
        var i = _plan.Tasks.IndexOf(sel);
        if (delta > 0 && (i == 0 || sel.OutlineLevel > _plan.Tasks[i - 1].OutlineLevel)) return;
        if (delta < 0 && sel.OutlineLevel <= 1) return;
        for (var k = i; k <= _plan.SubtreeEnd(i); k++) _plan.Tasks[k].OutlineLevel += delta;
        Changed(false);
    }

    private void Move(int dir)
    {
        if (Selected is not { } sel) return;
        var i = _plan.Tasks.IndexOf(sel);
        var end = _plan.SubtreeEnd(i);
        var block = _plan.Tasks.GetRange(i, end - i + 1);
        if (dir < 0)
        {
            var j = i - 1;
            while (j >= 0 && _plan.Tasks[j].OutlineLevel > sel.OutlineLevel) j--;
            if (j < 0 || _plan.Tasks[j].OutlineLevel < sel.OutlineLevel) return;
            _plan.Tasks.RemoveRange(i, block.Count);
            _plan.Tasks.InsertRange(j, block);
        }
        else
        {
            if (end + 1 >= _plan.Tasks.Count || _plan.Tasks[end + 1].OutlineLevel != sel.OutlineLevel) return;
            var end2 = _plan.SubtreeEnd(end + 1);
            _plan.Tasks.RemoveRange(i, block.Count);
            _plan.Tasks.InsertRange(end2 - block.Count + 1, block);
        }
        var keep = sel;
        _plan.Renumber();
        _selectedId = keep.Id;
        Changed(false);
    }
}
