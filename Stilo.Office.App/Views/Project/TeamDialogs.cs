using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Base delle piccole finestre di modifica del team: campi in colonna e pulsanti OK / Annulla.</summary>
internal abstract class FormWindow : Window
{
    protected readonly StackPanel Body = new() { Spacing = 10, Margin = new Thickness(20) };
    private readonly TextBlock _error = new() { Foreground = PUi.Crit, FontSize = 12, IsVisible = false, TextWrapping = TextWrapping.Wrap };

    protected FormWindow(string titleKey)
    {
        Title = Loc.T(titleKey);
        Width = 440; SizeToContent = SizeToContent.Height; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = PUi.Bg;
        Content = Body;
    }

    protected static StackPanel Field(string key, Control c)
    {
        var s = new StackPanel { Spacing = 3 };
        s.Children.Add(new TextBlock { Text = Loc.T(key), FontSize = 12, Foreground = PUi.Muted });
        s.Children.Add(c);
        return s;
    }

    protected void Finish()
    {
        Body.Children.Add(_error);
        var ok = new Button { Content = Loc.T("btn.ok"), IsDefault = true, MinWidth = 84, Background = PUi.Accent, Foreground = Brushes.White, HorizontalContentAlignment = HorizontalAlignment.Center };
        var cancel = new Button { Content = Loc.T("btn.cancel"), IsCancel = true, MinWidth = 84, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Click += (_, _) => { if (Apply() is { } err) { _error.Text = Loc.T(err); _error.IsVisible = true; } else Close(true); };
        cancel.Click += (_, _) => Close(false);
        Body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } });
    }

    /// <summary>Applica i valori; restituisce la chiave del messaggio d'errore, oppure null se è tutto a posto.</summary>
    protected abstract string? Apply();

    protected static NumericUpDown Money(double value) => new() { Minimum = 0, Maximum = 100000, Increment = 5, FormatString = "0.##", Value = (decimal)value };
}

/// <summary>Scheda di una persona del team: nome, ruolo, tariffa oraria propria, email e note.</summary>
internal sealed class PersonWindow : FormWindow
{
    private readonly ProjectPlan _plan;
    private readonly ProjectResource _person;
    private readonly TextBox _name = new(), _email = new(), _notes = new() { AcceptsReturn = true, Height = 60, TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox _role = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly NumericUpDown _rate;
    private readonly ComboBox _mode = new() { HorizontalAlignment = HorizontalAlignment.Stretch }, _office = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _effective = new() { FontSize = 12, Foreground = PUi.Muted };
    private readonly ComboBox _country = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _region = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private string? _regionCode;
    private readonly List<CheckBox> _days = new();

    public PersonWindow(ProjectPlan plan, ProjectResource person) : base("prj.person.title")
    {
        _plan = plan; _person = person;
        _name.Text = person.Name; _email.Text = person.Email; _notes.Text = person.Notes;
        _role.Items.Add(Loc.T("prj.role.none"));
        foreach (var r in plan.Roles) _role.Items.Add(r.Name);
        _role.SelectedIndex = person.RoleId is { } id ? Math.Max(0, plan.Roles.FindIndex(r => r.Id == id) + 1) : 0;
        _rate = Money(person.Rate);
        _role.SelectionChanged += (_, _) => UpdateEffective();
        _rate.ValueChanged += (_, _) => UpdateEffective();
        Body.Children.Add(Field("prj.person.name", _name));
        Body.Children.Add(Field("prj.person.role", _role));
        Body.Children.Add(Field("prj.person.rate", _rate));
        Body.Children.Add(_effective);
        foreach (var m in Enum.GetValues<WorkMode>()) _mode.Items.Add(Loc.T("prj.workmode." + m.ToString().ToLowerInvariant()));
        _mode.SelectedIndex = (int)person.WorkMode;
        _office.Items.Add(Loc.T("prj.role.none"));
        foreach (var o in plan.Offices) _office.Items.Add(o.Name);
        _office.SelectedIndex = person.OfficeId is { } oid ? Math.Max(0, plan.Offices.FindIndex(o => o.Id == oid) + 1) : 0;
        Body.Children.Add(Field("prj.person.workMode", _mode));
        Body.Children.Add(Field("prj.person.office", _office));
        // calendario personale: paese delle festività e giorni lavorativi (part-time)
        _country.Items.Add(Loc.T("prj.cal.sameAsProject") + (plan.Calendar.Country is { } pc ? " (" + HolidayCatalog.CountryName(pc) + ")" : ""));
        foreach (var c in HolidayCatalog.Countries) _country.Items.Add(HolidayCatalog.CountryName(c) + " (" + c + ")");
        _country.SelectedIndex = person.HolidayCountry == null ? 0 : Math.Max(0, HolidayCatalog.Countries.ToList().IndexOf(person.HolidayCountry) + 1);
        Body.Children.Add(Field("prj.cal.personHolidays", _country));
        _regionCode = person.HolidayRegion;
        void FillRegions()
        {
            var cc = _country.SelectedIndex > 0 ? HolidayCatalog.Countries[_country.SelectedIndex - 1] : plan.Calendar.Country;
            _region.Items.Clear(); _region.Items.Add(Loc.T("prj.cal.noRegion"));
            var regs = cc == null ? [] : HolidayCatalog.Regions(cc);
            foreach (var r in regs) _region.Items.Add(r.Name);
            var at = regs.ToList().FindIndex(r => r.Code == _regionCode);
            _region.SelectedIndex = at + 1;
            _region.IsEnabled = regs.Count > 0;
        }
        FillRegions();
        _country.SelectionChanged += (_, _) => { _regionCode = null; FillRegions(); };
        Body.Children.Add(Field("prj.cal.region", _region));
        var dayRow = new WrapPanel();
        var names = System.Globalization.CultureInfo.CurrentUICulture.DateTimeFormat.AbbreviatedDayNames;
        foreach (var d in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday })
            dayRow.Children.Add(new CheckBox { Content = names[(int)d], Tag = d, IsChecked = (person.WorkingDays ?? plan.Calendar.WorkingDays).Contains(d), Margin = new Thickness(0, 0, 10, 0) });
        _days.AddRange(dayRow.Children.OfType<CheckBox>());
        Body.Children.Add(Field("prj.cal.personDays", dayRow));
        Body.Children.Add(Field("prj.person.email", _email));
        Body.Children.Add(Field("prj.person.notes", _notes));
        UpdateEffective();
        Finish();
    }

    private ProjectRole? SelectedRole => _role.SelectedIndex > 0 && _role.SelectedIndex - 1 < _plan.Roles.Count ? _plan.Roles[_role.SelectedIndex - 1] : null;

    private void UpdateEffective()
    {
        var own = (double)(_rate.Value ?? 0);
        var rate = own > 0 ? own : SelectedRole?.Rate ?? 0;
        _effective.Text = Loc.T("prj.person.effective", _plan.Money(rate, 2));
    }

    protected override string? Apply()
    {
        var name = _name.Text?.Trim() ?? "";
        if (name.Length == 0) return "prj.person.errName";
        _person.Name = name;
        _person.RoleId = SelectedRole?.Id;
        _person.Rate = (double)(_rate.Value ?? 0);
        _person.WorkMode = (WorkMode)Math.Max(0, _mode.SelectedIndex);
        _person.OfficeId = _office.SelectedIndex > 0 && _office.SelectedIndex - 1 < _plan.Offices.Count ? _plan.Offices[_office.SelectedIndex - 1].Id : null;
        _person.HolidayCountry = _country.SelectedIndex > 0 ? HolidayCatalog.Countries[_country.SelectedIndex - 1] : null;
        var ccode = _person.HolidayCountry ?? _plan.Calendar.Country;
        var regList = ccode == null ? [] : HolidayCatalog.Regions(ccode);
        _person.HolidayRegion = _region.SelectedIndex > 0 && _region.SelectedIndex - 1 < regList.Count ? regList[_region.SelectedIndex - 1].Code : null;
        var chosen = _days.Where(c => c.IsChecked == true).Select(c => (DayOfWeek)c.Tag!).ToHashSet();
        if (chosen.Count == 0) return "prj.cal.errDays";
        _person.WorkingDays = chosen.SetEquals(_plan.Calendar.WorkingDays) ? null : chosen;
        _person.Email = string.IsNullOrWhiteSpace(_email.Text) ? null : _email.Text.Trim();
        _person.Notes = string.IsNullOrWhiteSpace(_notes.Text) ? null : _notes.Text;
        return null;
    }
}

/// <summary>Un ruolo con la sua tariffa oraria standard.</summary>
internal sealed class RoleWindow : FormWindow
{
    private readonly ProjectRole _role;
    private readonly TextBox _name = new();
    private readonly NumericUpDown _rate;

    public RoleWindow(ProjectRole role) : base("prj.role.title")
    {
        _role = role;
        _name.Text = role.Name;
        _rate = Money(role.Rate);
        Body.Children.Add(Field("prj.role.name", _name));
        Body.Children.Add(Field("prj.role.rate", _rate));
        Finish();
    }

    protected override string? Apply()
    {
        var name = _name.Text?.Trim() ?? "";
        if (name.Length == 0) return "prj.role.errName";
        _role.Name = name;
        _role.Rate = (double)(_rate.Value ?? 0);
        return null;
    }
}
