using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Economia del progetto: valuta, budget, ricavi e margine, costi non di personale (attrezzature, licenze, ufficio, cloud, IA) e FinOps.</summary>
public sealed class CostsView : UserControl
{
    private const string W = "2*,1.3*,1.4*,1.2*,1.2*,1.2*,160";
    private readonly ProjectPlan _plan;
    private readonly StackPanel _host = new() { Spacing = 8, Margin = new Thickness(22, 8, 22, 28) };

    public event Action? Changed;

    public CostsView(ProjectPlan plan)
    {
        _plan = plan;
        Content = new ScrollViewer { Content = _host, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Reload();
    }

    private string M(double v) => _plan.Money(v);

    private static IBrush Good(bool ok) => ok ? PUi.Accent : PUi.Crit;

    public void Reload()
    {
        _plan.Schedule();
        var e = Economics.Compute(_plan);
        _host.Children.Clear();

        _host.Children.Add(PTable.Section("prj.costs.economics", null, null, EditSettings, "prj.costs.settings"));
        var tiles = new WrapPanel();
        tiles.Children.Add(PTable.Tile(Loc.T("prj.costs.budget"), _plan.Budget > 0 ? M(_plan.Budget) : "–"));
        tiles.Children.Add(PTable.Tile(Loc.T("prj.costs.plan"), M(e.Bac), null, Loc.T("prj.costs.planHint", M(Economics.LabourCost(_plan)), M(Economics.ItemsCost(_plan)))));
        tiles.Children.Add(PTable.Tile(Loc.T("prj.costs.forecast"), M(e.Eac), Good(_plan.Budget <= 0 || e.Eac <= _plan.Budget), Loc.T("prj.costs.spent", M(e.Ac))));
        tiles.Children.Add(PTable.Tile(Loc.T("prj.costs.revenue"), _plan.Revenue > 0 ? M(_plan.Revenue) : "–"));
        if (_plan.Revenue > 0)
        {
            tiles.Children.Add(PTable.Tile(Loc.T("prj.costs.margin"), M(e.ForecastMargin), Good(e.ForecastMargin >= 0), e.ForecastMarginPct.ToString("0.#", PUi.Culture) + " %  ·  " + Loc.T("prj.costs.target", _plan.TargetMarginPct.ToString("0.#", PUi.Culture))));
            tiles.Children.Add(PTable.Tile(Loc.T("prj.costs.verdict"), e.ForecastMargin < 0 ? Loc.T("prj.costs.loss") : e.ForecastMarginPct < _plan.TargetMarginPct ? Loc.T("prj.costs.lowMargin") : Loc.T("prj.costs.ok"),
                e.ForecastMargin < 0 ? PUi.Crit : e.ForecastMarginPct < _plan.TargetMarginPct ? PUi.Br("#B45309") : PUi.Accent));
        }
        _host.Children.Add(tiles);

        // ── costi non di personale ──
        _host.Children.Add(PTable.Section("prj.costs.items", "prj.costs.add", AddItem));
        _host.Children.Add(PTable.Row(W, true, [Loc.T("prj.x.name"), Loc.T("prj.x.category"), Loc.T("prj.costs.providerOwner"), Loc.T("prj.x.total"), Loc.T("prj.x.actual"), Loc.T("prj.x.forecast")], null, 3));
        foreach (var i in _plan.CostItems.OrderBy(i => i.Date))
        {
            var owner = _plan.Resources.FirstOrDefault(r => r.Id == i.OwnerId)?.Name;
            var who = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            who.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(i.Provider) ? "–" : i.Provider, FontSize = 13 });
            if (owner != null || i.Category == CostCategory.Ai) who.Children.Add(new TextBlock { Text = owner ?? Loc.T("prj.costs.noOwner"), FontSize = 11, Foreground = owner == null ? PUi.Crit : PUi.Muted });
            var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(new TextBlock { Text = i.Name, FontWeight = FontWeight.SemiBold, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
            name.Children.Add(new TextBlock { Text = i.Monthly ? Loc.T("prj.costs.monthlyOf", M(i.Amount), i.Months) : PUi.Date(i.Date), FontSize = 11, Foreground = PUi.Muted });
            _host.Children.Add(PTable.Row(W, false, [name, Loc.T("prj.cost." + i.Category.ToString().ToLowerInvariant()), who, M(i.Total), i.ActualToDate is { } a ? M(a) : "–", M(Economics.ForecastOf(_plan, i))],
                PTable.Actions(("prj.edit.short", () => EditItem(i), false), ("prj.delete", () => { _plan.CostItems.Remove(i); Update(); }, true)), 3));
        }
        if (_plan.CostItems.Count == 0) _host.Children.Add(PTable.Empty("prj.costs.none"));

        // ── FinOps ──
        _host.Children.Add(new Border { Height = 14 });
        _host.Children.Add(PTable.Section("prj.finops.title", null, null));
        _host.Children.Add(new TextBlock { Text = Loc.T("prj.finops.help"), FontSize = 12, Foreground = PUi.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
        _host.Children.Add(PTable.Row("2*,1.3*,1.4*,1.2*,1.2*,1.2*,160", true, [Loc.T("prj.x.category"), Loc.T("prj.x.planned"), Loc.T("prj.x.actual"), Loc.T("prj.x.forecast"), Loc.T("prj.x.cap"), Loc.T("prj.finops.share")], null, 1));
        foreach (var cat in new[] { CostCategory.Cloud, CostCategory.Ai })
        {
            var f = Economics.FinOps(_plan, cat);
            var fc = new TextBlock { Text = M(f.Forecast), FontSize = 13, Foreground = f.OverCap ? PUi.Crit : PUi.Ink, FontWeight = f.OverCap ? FontWeight.SemiBold : FontWeight.Normal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            _host.Children.Add(PTable.Row("2*,1.3*,1.4*,1.2*,1.2*,1.2*,160", false, [Loc.T("prj.cost." + cat.ToString().ToLowerInvariant()), M(f.Planned), M(f.Actual), fc, f.Cap > 0 ? M(f.Cap) : "–", f.ShareOfCost.ToString("0.#", PUi.Culture) + " %"], null, 1));
        }
        foreach (var cat in new[] { CostCategory.Cloud, CostCategory.Ai })
        {
            var rows = Economics.ByProvider(_plan, cat);
            if (rows.Count == 0) continue;
            _host.Children.Add(new TextBlock { Text = Loc.T("prj.finops.byProvider", Loc.T("prj.cost." + cat.ToString().ToLowerInvariant())), FontSize = 14, FontWeight = FontWeight.SemiBold, Margin = new Thickness(4, 12, 0, 2) });
            foreach (var r in rows)
                _host.Children.Add(PTable.Row("2*,1.3*,1.4*,1.2*,1.2*,1.2*,160", false, [string.IsNullOrEmpty(r.Provider) ? Loc.T("prj.finops.noProvider") : r.Provider, M(r.Planned), M(r.Actual), M(r.Forecast), "", ""], null, 1));
        }
        var owner2 = _plan.Resources.FirstOrDefault(r => r.Id == _plan.AiOwnerId)?.Name;
        _host.Children.Add(new TextBlock { Text = Loc.T("prj.finops.aiOwner", owner2 ?? Loc.T("prj.costs.noOwner")), FontSize = 12.5, Foreground = owner2 == null ? PUi.Crit : PUi.Muted, Margin = new Thickness(4, 6) });
    }

    private void Update() { Reload(); Changed?.Invoke(); }

    private List<(string, object?)> People(bool none) =>
        (none ? new List<(string, object?)> { (Loc.T("prj.role.none"), null) } : new()).Concat(_plan.Resources.Select(r => (r.Name, (object?)r.Id))).ToList();

    private async void EditSettings()
    {
        var f = new List<Field>
        {
            new() { Label = "prj.costs.currency", Kind = FieldKind.Combo, Options = Currencies.All.Select(c => ($"{c.Symbol}  {c.Code} – {c.Name}", (object?)c.Code)).ToList(), Get = () => _plan.Currency, Set = v => _plan.Currency = (string)v! },
            new() { Label = "prj.costs.budgetField", Kind = FieldKind.Number, Get = () => _plan.Budget, Set = v => _plan.Budget = (double)v! },
            new() { Label = "prj.costs.revenueField", Kind = FieldKind.Number, Get = () => _plan.Revenue, Set = v => _plan.Revenue = (double)v! },
            new() { Label = "prj.costs.targetField", Kind = FieldKind.Number, Max = 100, Get = () => _plan.TargetMarginPct, Set = v => _plan.TargetMarginPct = (double)v! },
            new() { Label = "prj.costs.cloudCap", Kind = FieldKind.Number, Get = () => _plan.CloudBudget, Set = v => _plan.CloudBudget = (double)v! },
            new() { Label = "prj.costs.aiCap", Kind = FieldKind.Number, Get = () => _plan.AiBudget, Set = v => _plan.AiBudget = (double)v! },
            new() { Label = "prj.costs.aiOwner", Kind = FieldKind.Combo, Options = People(true), Get = () => _plan.AiOwnerId, Set = v => _plan.AiOwnerId = (int?)v },
            new() { Label = "prj.costs.statusDate", Kind = FieldKind.Date, Get = () => _plan.Today, Set = v => _plan.StatusDate = ((DateTime)v!).Date == DateTime.Today ? null : ((DateTime)v!).Date },
        };
        if (await PTable.Show(this, new FieldsWindow("prj.costs.settings", f))) Update();
    }

    private IEnumerable<Field> ItemFields(CostItem i) =>
    [
        new() { Label = "prj.x.name", Kind = FieldKind.Text, Required = true, Get = () => i.Name, Set = v => i.Name = (string)v! },
        new() { Label = "prj.x.category", Kind = FieldKind.Combo, Options = Enum.GetValues<CostCategory>().Select(c => (Loc.T("prj.cost." + c.ToString().ToLowerInvariant()), (object?)c)).ToList(), Get = () => i.Category, Set = v => i.Category = (CostCategory)v! },
        new() { Label = "prj.x.provider", Kind = FieldKind.Editable, Options = ProviderCatalog.For(i.Category).Select(n => (n, (object?)n)).ToList(), Get = () => i.Provider, Set = v => i.Provider = string.IsNullOrWhiteSpace((string?)v) ? null : (string)v! },
        new() { Label = "prj.x.owner", Kind = FieldKind.Combo, Options = People(true), Get = () => i.OwnerId, Set = v => i.OwnerId = (int?)v },
        new() { Label = "prj.x.amount", Kind = FieldKind.Number, Get = () => i.Amount, Set = v => i.Amount = (double)v! },
        new() { Label = "prj.x.date", Kind = FieldKind.Date, Get = () => i.Date, Set = v => i.Date = (DateTime)v! },
        new() { Label = "prj.x.monthly", Kind = FieldKind.Check, Get = () => i.Monthly, Set = v => i.Monthly = (bool)v! },
        new() { Label = "prj.x.months", Kind = FieldKind.Number, Max = 600, Get = () => (double)i.Months, Set = v => i.Months = Math.Max(1, (int)(double)v!) },
        new() { Label = "prj.costs.actualField", Kind = FieldKind.Number, Get = () => i.ActualToDate ?? 0, Set = v => i.ActualToDate = (double)v! > 0 ? (double)v! : null },
    ];

    private async void AddItem()
    {
        var i = new CostItem { Id = ProjectPlan.NextId(_plan.CostItems.Select(c => c.Id)), Date = _plan.Today };
        if (await PTable.Show(this, new FieldsWindow("prj.costs.itemTitle", ItemFields(i)))) { _plan.CostItems.Add(i); Update(); }
    }

    private async void EditItem(CostItem i) { if (await PTable.Show(this, new FieldsWindow("prj.costs.itemTitle", ItemFields(i)))) Update(); }
}
