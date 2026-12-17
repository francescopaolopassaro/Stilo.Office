using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Gestione del team: censimento delle persone, ruoli con tariffa standard, ore e costi per persona e per ruolo.</summary>
public sealed class TeamView : UserControl
{
    private static readonly string[] Cols = ["2*", "1.4*", "1*", "1*", "1*", "Auto"];
    private readonly ProjectPlan _plan;
    private readonly StackPanel _host = new() { Spacing = 8, Margin = new Thickness(22, 8, 22, 28) };

    /// <summary>Il team o i ruoli sono cambiati (il piano va ripianificato e salvato).</summary>
    public event Action? Changed;
    /// <summary>Si è premuto su una persona: va aperto il suo consuntivo mensile.</summary>
    public event Action<ProjectResource>? PersonOpened;

    public TeamView(ProjectPlan plan)
    {
        _plan = plan;
        Content = new ScrollViewer { Content = _host, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Reload();
    }

    private string Money(double v) => _plan.Money(v);
    private string Hours(double v) => v.ToString("0.#", PUi.Culture) + " " + Loc.T("prj.unit.hour");

    public void Reload()
    {
        _host.Children.Clear();
        var byRes = _plan.TotalsByResource();

        // ── persone ──
        _host.Children.Add(Header("prj.team.people", "prj.team.addPerson", AddPerson));
        _host.Children.Add(Row(true, Loc.T("prj.person.name"), Loc.T("prj.person.role"), Loc.T("prj.team.rate"), Loc.T("prj.team.hours"), Loc.T("prj.team.cost"), null));
        foreach (var p in _plan.Resources)
        {
            var role = _plan.RoleOf(p);
            var (h, c) = byRes.TryGetValue(p.Id, out var v) ? v : (0, 0);
            var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            name.Children.Add(Dot(PUi.Avatar(p.Id), p.Initials));
            name.Children.Add(new TextBlock { Text = p.Name, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var rateText = _plan.RateOf(p) is var r and > 0 ? _plan.Money(r, 2) + "/" + Loc.T("prj.unit.hour") + (p.Rate <= 0 && role != null ? " *" : "") : "–";
            var roleCell = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            roleCell.Children.Add(new TextBlock { Text = role?.Name ?? "–", FontSize = 13 });
            var office = _plan.Offices.FirstOrDefault(o => o.Id == p.OfficeId)?.Name;
            roleCell.Children.Add(new TextBlock { Text = Loc.T("prj.workmode." + p.WorkMode.ToString().ToLowerInvariant()) + (office != null && p.WorkMode != WorkMode.Remote ? " · " + office : ""), FontSize = 11, Foreground = PUi.Muted });
            var nation = p.HolidayCountry ?? _plan.Calendar.Country;
            var partTime = p.WorkingDays != null ? " · " + Loc.T("prj.cal.partTime", p.WorkingDays.Count) : "";
            if (nation != null || partTime.Length > 0)
                roleCell.Children.Add(new TextBlock { Text = (nation != null ? HolidayCatalog.CountryName(nation) + (p.HolidayCountry != null ? "" : " ·") : "") + partTime.TrimStart(' ', '·', ' ').Insert(0, nation != null && partTime.Length > 0 ? " " : ""), FontSize = 11, Foreground = p.HolidayCountry != null ? PUi.Accent : PUi.Muted });
            var prow = Row(false, name, roleCell, rateText, Hours(h), Money(c), Actions(p));
            prow.Cursor = new Cursor(StandardCursorType.Hand);
            prow.PointerPressed += (_, e) => { if (!(e.Source is Visual v && v.GetVisualAncestors().OfType<Button>().Any())) PersonOpened?.Invoke(p); };
            _host.Children.Add(prow);
        }
        if (_plan.Resources.Count == 0) _host.Children.Add(Empty("prj.team.noPeople"));

        // ── ruoli ──
        _host.Children.Add(new Border { Height = 18 });
        _host.Children.Add(Header("prj.team.roles", "prj.team.addRole", AddRole));
        _host.Children.Add(Row(true, Loc.T("prj.role.name"), Loc.T("prj.team.people"), Loc.T("prj.role.rate"), Loc.T("prj.team.hours"), Loc.T("prj.team.cost"), null));
        foreach (var t in _plan.TotalsByRole())
        {
            var role = t.Role;
            _host.Children.Add(Row(false, role?.Name ?? Loc.T("prj.role.none"), t.People.ToString(), role != null ? _plan.Money(role.Rate, 2) + "/" + Loc.T("prj.unit.hour") : "–", Hours(t.Hours), Money(t.Cost),
                role == null ? null : Actions(() => EditRole(role), () => { _plan.RemoveRole(role.Id); Update(); })));
        }
        if (_plan.Roles.Count == 0) _host.Children.Add(Empty("prj.team.noRoles"));

        // ── totale ──
        var total = new Border { Background = PUi.HeaderBg, CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12), Margin = new Thickness(0, 14, 0, 0) };
        var totalRow = new DockPanel();
        totalRow.Children.Add(new TextBlock { Text = Loc.T("prj.team.total"), FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        var amount = new TextBlock { Text = Money(_plan.TotalCost()), FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = PUi.Accent, HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(amount, Dock.Right);
        totalRow.Children.Insert(0, amount);
        total.Child = totalRow;
        _host.Children.Add(total);
        if (_plan.Resources.Any(p => p.Rate <= 0 && _plan.RoleOf(p) != null))
            _host.Children.Add(new TextBlock { Text = Loc.T("prj.team.roleRateNote"), FontSize = 11.5, Foreground = PUi.Muted });
    }

    private void Update() { Reload(); Changed?.Invoke(); }

    private static Control Dot(IBrush fill, string initials) => new Border
    {
        Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = fill, VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = initials, Foreground = Brushes.White, FontSize = 10, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };

    private static Control Header(string titleKey, string addKey, Action add)
    {
        var d = new DockPanel { Margin = new Thickness(0, 6, 0, 2) };
        var b = new Button { Content = "+ " + Loc.T(addKey), Padding = new Thickness(12, 5), Background = PUi.Accent, Foreground = Brushes.White };
        b.Click += (_, _) => add();
        DockPanel.SetDock(b, Dock.Right);
        d.Children.Add(b);
        d.Children.Add(new TextBlock { Text = Loc.T(titleKey), FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        return d;
    }

    private static Control Empty(string key) => new TextBlock { Text = Loc.T(key), Foreground = PUi.Muted, Margin = new Thickness(4, 6), FontSize = 13 };

    private Control Actions(ProjectResource p) => ActionsCore(() => EditPerson(p), () => { _plan.RemoveResource(p.Id); Update(); }, () => PersonOpened?.Invoke(p));
    private Control Actions(Action edit, Action delete) => ActionsCore(edit, delete, null);

    private Control ActionsCore(Action edit, Action delete, Action? hours)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        if (hours != null) { var h = new Button { Content = Loc.T("prj.ts.open"), Padding = new Thickness(8, 3), Background = Brushes.Transparent, Foreground = PUi.Accent }; h.Click += (_, _) => hours(); s.Children.Add(h); }
        var e = new Button { Content = Loc.T("prj.edit.short"), Padding = new Thickness(8, 3), Background = Brushes.Transparent };
        var d = new Button { Content = Loc.T("prj.delete"), Padding = new Thickness(8, 3), Background = Brushes.Transparent, Foreground = PUi.Crit };
        e.Click += (_, _) => edit(); d.Click += (_, _) => delete();
        s.Children.Add(e); s.Children.Add(d);
        return s;
    }

    private static Control Row(bool header, object first, object c2, string c3, string c4, string c5, Control? actions)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,1.4*,1.2*,1.1*,1.1*,260"), MinHeight = header ? 26 : 44 };
        void Put(object o, int col, bool right = false)
        {
            Control c = o as Control ?? new TextBlock { Text = (string)o, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                FontSize = header ? 11.5 : 13, FontWeight = header ? FontWeight.SemiBold : FontWeight.Normal, Foreground = header ? PUi.Muted : PUi.Ink,
                HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(right ? 0 : 0, 0, right ? 14 : 0, 0) };
            Grid.SetColumn(c, col); g.Children.Add(c);
        }
        Put(first, 0); Put(c2, 1); Put(c3, 2); Put(c4, 3, true); Put(c5, 4, true);
        if (actions != null) { actions.HorizontalAlignment = HorizontalAlignment.Right; actions.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(actions, 5); g.Children.Add(actions); }
        return new Border { Child = g, BorderBrush = PUi.Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(8, 0) };
    }

    private async void AddPerson()
    {
        var p = _plan.AddResource(Loc.T("prj.person.new"));
        if (!await ShowDialog(new PersonWindow(_plan, p))) _plan.RemoveResource(p.Id);
        Update();
    }

    private async void EditPerson(ProjectResource p) { if (await ShowDialog(new PersonWindow(_plan, p))) Update(); }

    private async void AddRole()
    {
        var r = _plan.AddRole(Loc.T("prj.role.new"));
        if (!await ShowDialog(new RoleWindow(r))) _plan.RemoveRole(r.Id);
        Update();
    }

    private async void EditRole(ProjectRole r) { if (await ShowDialog(new RoleWindow(r))) Update(); }

    private async Task<bool> ShowDialog(Window w) => TopLevel.GetTopLevel(this) is Window owner && await w.ShowDialog<bool>(owner);
}
