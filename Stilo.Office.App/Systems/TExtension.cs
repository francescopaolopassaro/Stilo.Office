using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Stilo.Office.Core;

namespace Stilo.Office.App.Systems;

/// <summary>
/// Testo localizzato in XAML: <c>Text="{sys:T home.new}"</c>. Si lega all'indicizzatore di
/// <see cref="Loc"/>, quindi cambia lingua al volo senza riaprire le finestre.
/// </summary>
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string key) => Key = key;

    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay };
}
