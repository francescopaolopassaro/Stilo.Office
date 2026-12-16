using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

public sealed partial class ImageEditorView
{
    private Button _retouchBtn = null!;
    private static readonly (ToolKind kind, string key)[] RetouchTools =
    [
        (ToolKind.Clone, "img.tool.clone"), (ToolKind.Heal, "img.tool.heal"), (ToolKind.Smudge, "img.tool.smudge"), (ToolKind.BlurBrush, "img.tool.blurbrush"),
        (ToolKind.SharpenBrush, "img.tool.sharpenbrush"), (ToolKind.Dodge, "img.tool.dodge"), (ToolKind.Burn, "img.tool.burn"), (ToolKind.Sponge, "img.tool.sponge"), (ToolKind.RedEye, "img.tool.redeye"), (ToolKind.HistoryBrush, "img.tool.historybrush"),
    ];

    /// <summary>Pulsante «Ritocco» con flyout di tutti gli strumenti a pennello di ritocco.</summary>
    private void InitRetouch()
    {
        var icon = (Geometry)Geometry.Parse("M12 3a3 3 0 013 3c0 1.5-1 2.3-1.5 3.5h3A2.5 2.5 0 0120 12v1H4v-1a2.5 2.5 0 012.5-2.5h3C9 8.3 9 7.5 9 6a3 3 0 013-3z M4 17h16v3H4z");
        var fly = new MenuFlyout { Placement = PlacementMode.RightEdgeAlignedTop };
        foreach (var (kind, key) in RetouchTools)
        {
            var k = kind; var mi = new MenuItem { Header = Loc.T(key) };
            mi.Click += (_, _) => SelectTool(k);
            fly.Items.Add(mi);
        }
        var setSrc = new MenuItem { Header = Loc.T("img.tool.historysrc") }; setSrc.Click += (_, _) => { _doc.SetHistorySource(); StatusText.Text = Loc.T("img.tool.historysrc.ok"); };
        fly.Items.Add(new Separator()); fly.Items.Add(setSrc);
        InitBrushTip();
        _retouchBtn = new Button { Tag = "Retouch", Flyout = fly };
        _retouchBtn.Classes.Add("ie"); _retouchBtn.Classes.Add("tool");
        var stampInk = (Geometry)Geometry.Parse("M12 3.2a2.6 2.6 0 011.8 4.5c-.4.4-.6.9-.5 1.4l.3 1.4h2.6a2.2 2.2 0 012.2 2.2v1.2H5.6v-1.2a2.2 2.2 0 012.2-2.2h2.6l.3-1.4c.1-.5-.1-1-.5-1.4A2.6 2.6 0 0112 3.2z M4.6 17.4h14.8v3.4H4.6z");
        var stampAcc = (Geometry)Geometry.Parse("M5.6 13.4v-1.2a2.2 2.2 0 012.2-2.2h8.4a2.2 2.2 0 012.2 2.2v1.2z");
        _retouchBtn.Content = new Panel { Children = { new Avalonia.Controls.Shapes.Path { Data = stampAcc, Classes = { "ico", "acc", "g" } }, new Avalonia.Controls.Shapes.Path { Data = stampInk, Classes = { "ico", "g" } } } };
        ToolTip.SetTip(_retouchBtn, Loc.T("img.tool.retouch"));
        var eraser = ToolBox.Children.OfType<Button>().First(b => b.Tag as string == "Eraser");
        ToolBox.Children.Insert(ToolBox.Children.IndexOf(eraser) + 1, _retouchBtn);
        Canvas.AltDown = (x, y) =>
        {
            if (_tools.Tool is not (ToolKind.Clone or ToolKind.Heal)) return false;
            _tools.SetCloneSource(x, y); StatusText.Text = Loc.T("img.clone.set"); return true;
        };
        _tools.CloneSourceMissing += () => StatusText.Text = Loc.T("img.clone.need");
    }
}
