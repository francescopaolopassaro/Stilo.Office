using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Project;

namespace Stilo.Office.App.Views.Project;

/// <summary>Finestra di modifica di un'attività: nome, durata, avanzamento, dipendenze, vincolo, assegnatari e note.</summary>
public sealed class TaskEditorWindow : Window
{
    private readonly ProjectPlan _plan;
    private readonly ProjectTask _task;
    private readonly TextBox _name = new(), _depends = new(), _notes = new() { AcceptsReturn = true, Height = 64, TextWrapping = TextWrapping.Wrap };
    private readonly NumericUpDown _days = new() { Minimum = 0, Maximum = 5000, Increment = 1, FormatString = "0.##" };
    private readonly NumericUpDown _percent = new() { Minimum = 0, Maximum = 100, Increment = 5, FormatString = "0" };
    private readonly ComboBox _constraint = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CalendarDatePicker _start = new();
    private readonly ComboBox _type = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly NumericUpDown _work = new() { Minimum = 0, Maximum = 1_000_000, Increment = 8, FormatString = "0.##" };
    private readonly CheckBox _manual = new();
    private readonly List<(CustomField F, Control C)> _custom = new();
    private readonly List<(ProjectResource res, CheckBox box)> _resources = new();
    private readonly TextBlock _error = new() { Foreground = PUi.Crit, FontSize = 12, IsVisible = false, TextWrapping = TextWrapping.Wrap };

    public TaskEditorWindow(ProjectPlan plan, ProjectTask task)
    {
        _plan = plan; _task = task;
        Title = Loc.T("prj.edit.title");
        Width = 460; SizeToContent = SizeToContent.Height; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = PUi.Bg;

        _name.Text = task.Name;
        _days.Value = (decimal)task.DurationDays;
        _days.IsEnabled = !task.IsSummary;
        _percent.Value = (decimal)Math.Round(task.PercentComplete);
        _percent.IsEnabled = !task.IsSummary;
        _depends.Text = DependencyText.Format(task.Predecessors);
        _depends.IsEnabled = !task.IsSummary;
        _depends.Watermark = "2, 3SS+1";
        _notes.Text = task.Notes;
        foreach (var ct in Enum.GetValues<ConstraintType>()) _constraint.Items.Add(new ComboBoxItem { Content = Loc.T("prj.constraint." + ct.ToString().ToLowerInvariant()), Tag = ct });
        _constraint.SelectedIndex = task.ConstraintDate == null ? 0 : (int)task.Constraint;
        _constraint.SelectionChanged += (_, _) => _start.IsEnabled = !task.IsSummary && SelectedConstraint != ConstraintType.Asap;
        _start.SelectedDate = task.ConstraintDate ?? task.Start;

        var panel = new StackPanel { Spacing = 10, Margin = new Thickness(20) };
        panel.Children.Add(Field("prj.edit.name", _name));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*") };
        var d = Field("prj.edit.duration", _days); var p = Field("prj.edit.percent", _percent);
        Grid.SetColumn(p, 2); row.Children.Add(d); row.Children.Add(p);
        panel.Children.Add(row);
        panel.Children.Add(Field("prj.edit.depends", _depends));
        var constraint = new StackPanel { Spacing = 4 };
        constraint.Children.Add(new TextBlock { Text = Loc.T("prj.edit.constraint"), FontSize = 12, Foreground = PUi.Muted }); constraint.Children.Add(_constraint); constraint.Children.Add(_start);
        _start.IsEnabled = !task.IsSummary && SelectedConstraint != ConstraintType.Asap;
        _constraint.IsEnabled = !task.IsSummary;
        panel.Children.Add(constraint);
        if (!task.IsSummary)
        {
            foreach (var tt in Enum.GetValues<TaskType>()) _type.Items.Add(new ComboBoxItem { Content = Loc.T("prj.type." + tt.ToString().ToLowerInvariant()), Tag = tt });
            _type.SelectedIndex = (int)task.Type;
            _work.Value = (decimal)(task.FixedWorkHours ?? _plan.WorkHours(task));
            _manual.Content = Loc.T("prj.edit.manual"); _manual.IsChecked = task.IsManual;
            var typeRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*") };
            var tf = Field("prj.edit.type", _type); var wf = Field("prj.edit.work", _work); Grid.SetColumn(wf, 2);
            typeRow.Children.Add(tf); typeRow.Children.Add(wf);
            panel.Children.Add(typeRow);
            panel.Children.Add(_manual);
        }
        foreach (var cf in plan.CustomFields)
        {
            task.Custom.TryGetValue(cf.Id, out var cur);
            Control c = cf.Kind switch
            {
                CustomFieldKind.Flag => new CheckBox { IsChecked = cur == "1" },
                CustomFieldKind.Date => new CalendarDatePicker { SelectedDate = DateTime.TryParse(cur, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dd) ? dd : null },
                CustomFieldKind.Number => new NumericUpDown { Minimum = -1_000_000_000, Maximum = 1_000_000_000, FormatString = "0.##", Value = decimal.TryParse(cur, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var nn) ? nn : null },
                _ => new TextBox { Text = cur },
            };
            _custom.Add((cf, c));
            var f = new StackPanel { Spacing = 3 };
            f.Children.Add(new TextBlock { Text = cf.Name, FontSize = 12, Foreground = PUi.Muted }); f.Children.Add(c);
            panel.Children.Add(f);
        }
        if (plan.Resources.Count > 0 && !task.IsSummary)
        {
            var list = new WrapPanel();
            foreach (var r in plan.Resources)
            {
                var box = new CheckBox { Content = r.Name, IsChecked = task.Assignments.Any(a => a.ResourceId == r.Id), Margin = new Thickness(0, 0, 12, 0) };
                _resources.Add((r, box)); list.Children.Add(box);
            }
            panel.Children.Add(Field("prj.edit.assigned", list));
        }
        panel.Children.Add(Field("prj.edit.notes", _notes));
        panel.Children.Add(_error);

        var ok = new Button { Content = Loc.T("btn.ok"), IsDefault = true, MinWidth = 84, Background = PUi.Accent, Foreground = Brushes.White, HorizontalContentAlignment = HorizontalAlignment.Center };
        var cancel = new Button { Content = Loc.T("btn.cancel"), IsCancel = true, MinWidth = 84, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Click += (_, _) => Apply();
        cancel.Click += (_, _) => Close(false);
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } });
        Content = panel;
    }

    private ConstraintType SelectedConstraint => (_constraint.SelectedItem as ComboBoxItem)?.Tag is ConstraintType c ? c : ConstraintType.Asap;

    private static StackPanel Field(string key, Control c)
    {
        var s = new StackPanel { Spacing = 3 };
        s.Children.Add(new TextBlock { Text = Loc.T(key), FontSize = 12, Foreground = PUi.Muted });
        s.Children.Add(c);
        return s;
    }

    private void Apply()
    {
        var name = _name.Text?.Trim() ?? "";
        if (name.Length == 0) { Fail("prj.edit.errName"); return; }
        if (!DependencyText.TryParse(_depends.Text, out var deps) || deps.Any(x => x.TaskId == _task.Id || _plan.Find(x.TaskId) == null)) { Fail("prj.edit.errDepends"); return; }
        _task.Name = name;
        if (!_task.IsSummary)
        {
            _task.DurationDays = (double)(_days.Value ?? 0);
            _task.PercentComplete = (double)(_percent.Value ?? 0);
            _task.Predecessors.Clear();
            _task.Predecessors.AddRange(deps);
            if (SelectedConstraint != ConstraintType.Asap && _start.SelectedDate is { } d) { _task.Constraint = SelectedConstraint; _task.ConstraintDate = d.Date; }
            else { _task.Constraint = ConstraintType.Asap; _task.ConstraintDate = null; }
            if (_resources.Count > 0)
            {
                _task.Assignments.Clear();
                var old = _task.Assignments.ToList();
                _task.Assignments.Clear();
                foreach (var (res, box) in _resources.Where(r => r.box.IsChecked == true))
                    _task.Assignments.Add(new Assignment(res.Id, old.FirstOrDefault(a => a.ResourceId == res.Id)?.Units ?? 1));
            }
            _task.Type = (_type.SelectedItem as ComboBoxItem)?.Tag is TaskType tt ? tt : TaskType.FixedUnits;
            _task.FixedWorkHours = _task.Type == TaskType.FixedWork ? (double)(_work.Value ?? 0) : null;
            _task.IsManual = _manual.IsChecked == true && _task.ConstraintDate != null;
            if (_manual.IsChecked == true && _task.ConstraintDate == null && _start.SelectedDate is { } md) { _task.IsManual = true; _task.ConstraintDate = md.Date; _task.Constraint = ConstraintType.StartNoEarlierThan; }
        }
        foreach (var (f, c) in _custom)
        {
            var v = c switch
            {
                CheckBox cb => cb.IsChecked == true ? "1" : "",
                CalendarDatePicker dp => dp.SelectedDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                NumericUpDown nu => nu.Value?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "",
                TextBox tb => tb.Text?.Trim() ?? "",
                _ => "",
            };
            if (v.Length == 0) _task.Custom.Remove(f.Id); else _task.Custom[f.Id] = v;
        }
        _task.Notes = string.IsNullOrWhiteSpace(_notes.Text) ? null : _notes.Text;
        Close(true);
    }

    private void Fail(string key) { _error.Text = Loc.T(key); _error.IsVisible = true; }
}
