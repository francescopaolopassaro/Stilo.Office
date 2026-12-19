using Avalonia.Controls;
using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Ai;

/// <summary>La dock «Intelligenza Artificiale» staccata dalla finestra principale: si sposta, si ridimensiona e si può tenere su un altro schermo.</summary>
public sealed class AiWindow : Window
{
    public AiWindow(AiDock dock)
    {
        Title = Loc.T("ia.title");
        Width = 420; Height = 720; MinWidth = 340; MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = dock;
    }
}
