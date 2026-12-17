using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Project;

internal enum FieldKind { Text, Secret, Multiline, Number, Date, Time, Combo, Check, Multi, Editable }

/// <summary>Un campo di una finestra di modifica generica: come si legge, come si scrive e come si presenta.</summary>
internal sealed class Field
{
    public string Label = "";
    public FieldKind Kind;
    public Func<object?> Get = () => null;
    public Action<object?> Set = _ => { };
    public List<(string Text, object? Value)> Options = new();
    public bool Required;
    public decimal Max = 1_000_000_000;
    public double Height = 70;
}

/// <summary>Finestra di modifica generica: una colonna di campi, convalida e OK / Annulla.</summary>
internal sealed class FieldsWindow : FormWindow
{
    private readonly List<(Field F, Control C)> _items = new();
    private readonly Func<object?[], string?>? _validate;

    public FieldsWindow(string titleKey, IEnumerable<Field> fields, Func<object?[], string?>? validate = null) : base(titleKey)
    {
        _validate = validate;
        foreach (var f in fields)
        {
            Control c = f.Kind switch
            {
                FieldKind.Text => new TextBox { Text = f.Get() as string },
                FieldKind.Secret => new TextBox { Text = f.Get() as string, PasswordChar = '•' },
                FieldKind.Multiline => new TextBox { Text = f.Get() as string, AcceptsReturn = true, Height = f.Height, TextWrapping = TextWrapping.Wrap },
                FieldKind.Number => new NumericUpDown { Minimum = 0, Maximum = f.Max, Increment = 1, FormatString = "0.##", Value = Convert.ToDecimal(f.Get() ?? 0.0) },
                FieldKind.Date => new CalendarDatePicker { SelectedDate = f.Get() as DateTime? ?? DateTime.Today, HorizontalAlignment = HorizontalAlignment.Stretch },
                FieldKind.Time => new TextBox { Text = ((TimeSpan)(f.Get() ?? TimeSpan.Zero)).ToString(@"hh\:mm"), Watermark = "HH:mm" },
                FieldKind.Check => new CheckBox { IsChecked = f.Get() as bool? ?? false, Content = Loc.T(f.Label) },
                FieldKind.Multi => MultiBox(f),
                FieldKind.Editable => Editable(f),
                _ => ComboBox(f),
            };
            _items.Add((f, c));
            Body.Children.Add(f.Kind == FieldKind.Check ? c : Field(f.Label, c));
        }
        Width = 480;
        Finish();
    }

    private static Control ComboBox(Field f)
    {
        var cb = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var o in f.Options) cb.Items.Add(o.Text);
        var cur = f.Get();
        cb.SelectedIndex = Math.Max(0, f.Options.FindIndex(o => Equals(o.Value, cur)));
        return cb;
    }

    /// <summary>A list of suggestions that also accepts any typed value.</summary>
    private static Control Editable(Field f)
    {
        var cb = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, IsEditable = true, Text = f.Get() as string ?? "" };
        foreach (var o in f.Options) cb.Items.Add(o.Text);
        return cb;
    }

    private static Control MultiBox(Field f)
    {
        var sp = new StackPanel { Spacing = 2 };
        var cur = f.Get() as List<int> ?? new();
        foreach (var o in f.Options) sp.Children.Add(new CheckBox { Content = o.Text, Tag = o.Value, IsChecked = o.Value is int i && cur.Contains(i) });
        return new ScrollViewer { MaxHeight = 150, Content = sp };
    }

    private static object? Read(Field f, Control c, out string? error)
    {
        error = null;
        switch (f.Kind)
        {
            case FieldKind.Text or FieldKind.Secret or FieldKind.Multiline:
                var s = ((TextBox)c).Text?.Trim() ?? "";
                if (f.Required && s.Length == 0) error = f.Label + ".required";
                return s;
            case FieldKind.Number: return (double)(((NumericUpDown)c).Value ?? 0);
            case FieldKind.Date: return ((CalendarDatePicker)c).SelectedDate?.Date ?? DateTime.Today;
            case FieldKind.Time:
                if (!TimeSpan.TryParse(((TextBox)c).Text?.Trim(), out var ts) || ts < TimeSpan.Zero || ts >= TimeSpan.FromDays(1)) { error = "prj.err.time"; return TimeSpan.Zero; }
                return ts;
            case FieldKind.Editable: return ((ComboBox)c).Text?.Trim() ?? "";
            case FieldKind.Check: return ((CheckBox)c).IsChecked == true;
            case FieldKind.Multi:
                return ((StackPanel)((ScrollViewer)c).Content!).Children.OfType<CheckBox>().Where(x => x.IsChecked == true && x.Tag is int).Select(x => (int)x.Tag!).ToList();
            default:
                var cb = (ComboBox)c;
                return f.Options.Count == 0 ? null : f.Options[Math.Max(0, cb.SelectedIndex)].Value;
        }
    }

    protected override string? Apply()
    {
        var values = new object?[_items.Count];
        for (var i = 0; i < _items.Count; i++)
        {
            values[i] = Read(_items[i].F, _items[i].C, out var err);
            if (err != null) return err.EndsWith(".required") ? "prj.err.required" : err;
            if (_items[i].F.Kind == FieldKind.Combo && _items[i].F.Required && values[i] == null) return "prj.err.required";
        }
        if (_validate?.Invoke(values) is { } bad) return bad;
        for (var i = 0; i < _items.Count; i++) _items[i].F.Set(values[i]);
        return null;
    }
}

/// <summary>Pezzi comuni delle tabelle di gestione (intestazione di sezione, riga, azioni).</summary>
internal static class PTable
{
    public static Control Section(string titleKey, string? addKey, Action? add, Action? extra = null, string? extraKey = null)
    {
        var d = new DockPanel { Margin = new Thickness(0, 6, 0, 2) };
        if (addKey != null && add != null)
        {
            var b = new Button { Content = "+ " + Loc.T(addKey), Padding = new Thickness(12, 5), Background = PUi.Accent, Foreground = Brushes.White };
            b.Click += (_, _) => add();
            DockPanel.SetDock(b, Dock.Right);
            d.Children.Add(b);
        }
        if (extra != null && extraKey != null)
        {
            var e = new Button { Content = Loc.T(extraKey), Padding = new Thickness(12, 5), Margin = new Thickness(0, 0, 8, 0) };
            e.Click += (_, _) => extra();
            DockPanel.SetDock(e, Dock.Right);
            d.Children.Add(e);
        }
        d.Children.Add(new TextBlock { Text = Loc.T(titleKey), FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        return d;
    }

    public static Control Row(string widths, bool header, IReadOnlyList<object?> cells, Control? actions, int rightFrom = int.MaxValue)
    {
        var cols = widths.Split(',');
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(widths), MinHeight = header ? 26 : 42 };
        for (var i = 0; i < cells.Count; i++)
        {
            var right = i >= rightFrom;
            Control c = cells[i] as Control ?? new TextBlock
            {
                Text = cells[i]?.ToString() ?? "", VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                FontSize = header ? 11.5 : 13, FontWeight = header ? FontWeight.SemiBold : FontWeight.Normal, Foreground = header ? PUi.Muted : PUi.Ink,
                HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(0, 0, right ? 14 : 8, 0),
            };
            Grid.SetColumn(c, i); g.Children.Add(c);
        }
        if (actions != null) { actions.HorizontalAlignment = HorizontalAlignment.Right; actions.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(actions, cols.Length - 1); g.Children.Add(actions); }
        return new Border { Child = g, BorderBrush = PUi.Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(8, 0) };
    }

    public static Control Actions(params (string Key, Action Do, bool Danger)[] list)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var (key, act, danger) in list)
        {
            var b = new Button { Content = Loc.T(key), Padding = new Thickness(8, 3), Background = Brushes.Transparent, Foreground = danger ? PUi.Crit : PUi.Ink };
            b.Click += (_, _) => act();
            s.Children.Add(b);
        }
        return s;
    }

    public static Control Empty(string key) => new TextBlock { Text = Loc.T(key), Foreground = PUi.Muted, Margin = new Thickness(4, 6), FontSize = 13 };

    public static Control Tile(string label, string value, IBrush? valueBrush = null, string? hint = null)
    {
        var s = new StackPanel { Spacing = 2 };
        s.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Foreground = PUi.Muted });
        s.Children.Add(new TextBlock { Text = value, FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = valueBrush ?? PUi.Ink });
        if (hint != null) s.Children.Add(new TextBlock { Text = hint, FontSize = 11, Foreground = PUi.Muted });
        return new Border { Child = s, Background = PUi.Bg, BorderBrush = PUi.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12), MinWidth = 170, Margin = new Thickness(0, 0, 12, 12) };
    }

    public static async Task<bool> Show(Control owner, Window w) => TopLevel.GetTopLevel(owner) is Window o && await w.ShowDialog<bool>(o);
}
