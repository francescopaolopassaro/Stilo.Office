using Stilo.Office.Core;

namespace Stilo.Office.App.Views.Project;

/// <summary>Ponti verso la finestra principale, impostati all'avvio: il modulo Project non conosce gli altri moduli.</summary>
public static class ProjectActions
{
    /// <summary>Apre un file in Stilo Office (nel modulo giusto); falso se il formato non è gestito.</summary>
    public static Func<string, bool>? OpenInApp { get; set; }
    /// <summary>Apre un documento nuovo e vuoto nel modulo indicato.</summary>
    public static Action<OfficeModule>? NewIn { get; set; }
    /// <summary>Porta alla home di Stilo Office, sull'elenco dei modelli.</summary>
    public static Action? BrowseTemplates { get; set; }
}

/// <summary>Importazione di un file XML di Microsoft Project: crea un .sprj accanto al file e lo apre.</summary>
public static class ProjectImport
{
    /// <summary>Sfoglia file: un .sprj si apre, un XML di Microsoft Project si importa.</summary>
    public static async Task<(string Message, bool Error)?> OpenOrImportAsync(Avalonia.Controls.Control owner)
    {
        if (Avalonia.Controls.TopLevel.GetTopLevel(owner) is not { } top) return null;
        var files = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            AllowMultiple = false, Title = Loc.T("prj.wiz.openTitle"),
            FileTypeFilter =
            [
                new Avalonia.Platform.Storage.FilePickerFileType(Loc.T("prj.wiz.openFilter")) { Patterns = ["*.sprj", "*.xml"] },
                new Avalonia.Platform.Storage.FilePickerFileType("Stilo Project") { Patterns = ["*.sprj"] },
                new Avalonia.Platform.Storage.FilePickerFileType("Microsoft Project XML") { Patterns = ["*.xml"] },
            ],
        });
        if (files.Count == 0 || Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(files[0]) is not { } path) return null;
        if (path.EndsWith(Stilo.Office.Project.ProjectFile.Extension, StringComparison.OrdinalIgnoreCase))
            return ProjectActions.OpenInApp?.Invoke(path) == true ? (path, false) : (Loc.T("prj.exchange.err", path), true);
        return await ImportFileAsync(owner, path);
    }

    private static async Task<(string Message, bool Error)> ImportFileAsync(Avalonia.Controls.Control owner, string path)
    {
        try
        {
            using var veil = StiloBusy.Show(owner, Loc.T("prj.busy.import"));
            var target = await Task.Run(() =>
            {
                var plan = Stilo.Office.Project.MsProjectXml.Import(File.ReadAllText(path));
                var dir = Path.GetDirectoryName(path)!; var baseName = Path.GetFileNameWithoutExtension(path);
                var t = Path.Combine(dir, baseName + Stilo.Office.Project.ProjectFile.Extension);
                for (var i = 2; File.Exists(t); i++) t = Path.Combine(dir, $"{baseName} ({i}){Stilo.Office.Project.ProjectFile.Extension}");
                Stilo.Office.Project.ProjectFile.Save(plan, t);
                return t;
            });
            ProjectActions.OpenInApp?.Invoke(target);
            return (Loc.T("prj.exchange.saved", target), false);
        }
        catch (Exception ex) { return (Loc.T("prj.exchange.err", ex.Message), true); }
    }

    public static async Task<(string Message, bool Error)?> RunAsync(Avalonia.Controls.Control owner)
    {
        if (Avalonia.Controls.TopLevel.GetTopLevel(owner) is not { } top) return null;
        var files = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            AllowMultiple = false, FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("Microsoft Project XML") { Patterns = ["*.xml"] }],
        });
        if (files.Count == 0 || Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(files[0]) is not { } path) return null;
        return await ImportFileAsync(owner, path);
    }
}
