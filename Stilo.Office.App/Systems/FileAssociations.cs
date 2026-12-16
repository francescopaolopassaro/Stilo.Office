using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;
using Stilo.Office.Core;

namespace Stilo.Office.App.Systems;

/// <summary>
/// Associazioni file per sistema operativo (Fase 7): un solo eseguibile gestisce tutti i
/// formati Stilo. Windows: HKCU\Software\Classes (per utente, senza admin). Linux: file
/// .desktop + ~/.config/mimeapps.list. macOS: CFBundleDocumentTypes dell'Info.plist del bundle.
/// </summary>
public static class FileAssociations
{
    /// <summary>ProgID Windows (e prefisso degli identificatori macOS).</summary>
    public const string ProgId = "StiloOffice.Document";

    /// <summary>Prefisso dei ProgID per modulo (StiloOffice.Writer, .Calc, .Presentation, .Pdf).</summary>
    public const string ProgIdPrefix = "StiloOffice.";
    public const string BundlePrefix = "org.stilooffice.";
    public const string DesktopFileName = "stilo-office.desktop";

    public static string PlatformName =>
        OperatingSystem.IsWindows() ? "Windows" :
        OperatingSystem.IsMacOS() ? "macOS" :
        OperatingSystem.IsLinux() ? "Linux" : "Sconosciuta";

    /// <summary>Stato per estensione: true = già associata a Stilo Office.</summary>
    public static IReadOnlyDictionary<string, bool> GetStatus()
    {
        var status = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var ext in FileFormats.AllExtensions)
        {
            try
            {
                status[ext] = OperatingSystem.IsWindows() ? WindowsIsInstalled(ext)
                    : OperatingSystem.IsLinux() ? LinuxIsInstalled(ext)
                    : OperatingSystem.IsMacOS() ? MacIsInstalled(ext)
                    : false;
            }
            catch
            {
                status[ext] = false;
            }
        }
        return status;
    }

    public static string Install()
    {
        try
        {
            if (OperatingSystem.IsWindows()) return WindowsInstall();
            if (OperatingSystem.IsLinux()) return LinuxInstall();
            if (OperatingSystem.IsMacOS()) return MacInstall();
            return "Sistema operativo non supportato.";
        }
        catch (Exception ex)
        {
            return "Installazione fallita: " + ex.Message;
        }
    }

    public static string Remove()
    {
        try
        {
            if (OperatingSystem.IsWindows()) return WindowsRemove();
            if (OperatingSystem.IsLinux()) return LinuxRemove();
            if (OperatingSystem.IsMacOS()) return MacRemove();
            return "Sistema operativo non supportato.";
        }
        catch (Exception ex)
        {
            return "Rimozione fallita: " + ex.Message;
        }
    }

    /// <summary>Istruzioni specifiche della piattaforma, mostrate nella finestra Impostazioni.</summary>
    public static string Instructions => OperatingSystem.IsWindows()
        ? "Su Windows le associazioni vengono scritte in HKCU\\Software\\Classes (per l'utente corrente, " +
          "senza privilegi di amministrazione): ProgID per modulo (" + ProgIdPrefix + "Writer/Calc/Presentation/Pdf, ognuno con la propria icona) + comando \"" + ExeName() + " \\\"%1\\\"\". " +
          "Se Windows chiede con quale app aprire il file, scegli Stilo Office e spunta «Usa sempre». " +
          "Nel registro HKCU ha precedenza l'eventuale scelta già registrata in FileExts\\…\\UserChoice."
        : OperatingSystem.IsLinux()
        ? "Su Linux viene creato il file " + DesktopFileName + " in ~/.local/share/applications (con tutte le MimeType " +
          "gestite) e registrate le voci in ~/.config/mimeapps.list ([Default Applications] e [Added Associations]). " +
          "Se il menu di contesto non si aggiorna subito, esegui: update-desktop-database ~/.local/share/applications " +
          "e update-mime-database ~/.local/share/mime."
        : OperatingSystem.IsMacOS()
        ? "Su macOS le associazioni sono nel CFBundleDocumentTypes dell'Info.plist del bundle .app: l'eseguibile " +
          "deve trovarsi dentro Stilo.Office.app/Contents/MacOS/. Dopo l'installazione viene eseguito lsregister " +
          "-f sul bundle. Senza bundle (.app) le associazioni non possono essere installate: usa il pacchetto della " +
          "Fase 8."
        : "Sistema operativo non supportato.";

    // ── Nomi amichevoli / MIME ────────────────────────────────────────────────────────────

    private static string FriendlyNameOf(string ext) => FileFormats.ModuleOf("x" + ext) switch
    {
        OfficeModule.Calc => "Foglio di calcolo Stilo",
        OfficeModule.Presentations => "Presentazione Stilo",
        OfficeModule.Pdf => "Documento PDF Stilo",
        OfficeModule.Diagrams => "Diagramma Stilo",
        OfficeModule.Images => "Immagine Stilo",
        _ => "Documento Stilo",
    };

    private static string MimeOf(string ext) => ext switch
    {
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".dotx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.template",
        ".html" or ".htm" => "text/html",
        ".md" or ".markdown" => "text/markdown",
        ".txt" => "text/plain",
        ".pdf" => "application/pdf",
        ".vsdx" or ".vstx" or ".vssx" => "application/vnd.ms-visio.drawing",
        ".vsd" or ".vdx" => "application/vnd.visio",
        ".mmd" or ".mermaid" => "text/vnd.mermaid",
        ".sdi" => "application/x-stilo-diagram",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".bmp" => "image/bmp", ".tif" or ".tiff" => "image/tiff",
        ".tga" => "image/x-tga",
        ".psd" => "image/vnd.adobe.photoshop",
        ".sip" => "application/x-stilo-image",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ".xlsm" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.macroEnabled",
        ".xltx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.template",
        ".csv" => "text/csv",
        ".tsv" => "text/tab-separated-values",
        ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        ".potx" => "application/vnd.openxmlformats-officedocument.presentationml.template",
        _ => "application/octet-stream",
    };

    /// <summary>ProgID per modulo: ognuno ha la propria icona (DefaultIcon).</summary>
    private static string ProgIdOf(string ext) => FileFormats.ModuleOf("x" + ext) switch
    {
        OfficeModule.Calc => ProgIdPrefix + "Calc",
        OfficeModule.Presentations => ProgIdPrefix + "Presentation",
        OfficeModule.Pdf => ProgIdPrefix + "Pdf",
        OfficeModule.Diagrams => ProgIdPrefix + "Diagrams",
        OfficeModule.Images => ProgIdPrefix + "Images",
        _ => ProgIdPrefix + "Writer",
    };

    private static readonly string[] AllProgIds =
        [ProgIdPrefix + "Writer", ProgIdPrefix + "Calc", ProgIdPrefix + "Presentation", ProgIdPrefix + "Pdf", ProgIdPrefix + "Diagrams", ProgIdPrefix + "Images", ProgId];

    private static string IconFileOf(string progId) =>
        progId == ProgIdPrefix + "Calc" ? "calc.ico" :
        progId == ProgIdPrefix + "Presentation" ? "presentation.ico" :
        progId == ProgIdPrefix + "Pdf" ? "pdf.ico" :
        progId == ProgIdPrefix + "Images" ? "images.ico" :
        progId == ProgIdPrefix + "Diagrams" ? "diagrams.ico" : "writer.ico";

    private static string FriendlyProgName(string progId) =>
        progId == ProgIdPrefix + "Calc" ? "Foglio di calcolo Stilo Office" :
        progId == ProgIdPrefix + "Presentation" ? "Presentazione Stilo Office" :
        progId == ProgIdPrefix + "Pdf" ? "Documento PDF Stilo Office" :
        progId == ProgIdPrefix + "Images" ? "Immagine Stilo Office" :
        progId == ProgIdPrefix + "Diagrams" ? "Diagramma Stilo Office" : "Documento Stilo Office";

    private static string ExePath() =>
        Environment.ProcessPath ?? throw new InvalidOperationException("Percorso dell'eseguibile sconosciuto.");

    private static string ExeName() => Path.GetFileName(ExePath());

    // ── Windows ───────────────────────────────────────────────────────────────────────────

    [SupportedOSPlatform("windows")]
    private static bool WindowsIsInstalled(string ext)
    {
        using var key = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{ext}");
        return string.Equals(key?.GetValue(null) as string, ProgIdOf(ext), StringComparison.OrdinalIgnoreCase);
    }

    [SupportedOSPlatform("windows")]
    private static string WindowsInstall()
    {
        var exe = ExePath();

        using (var classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes"))
        {
            foreach (var progId in AllProgIds.Where(p => p != ProgId))
            {
                using var prog = classes.CreateSubKey(progId);
                prog.SetValue(null, FriendlyProgName(progId));
                prog.SetValue("FriendlyTypeName", FriendlyProgName(progId));
                using (var cmd = prog.CreateSubKey(@"shell\open\command"))
                {
                    cmd.SetValue(null, $"\"{exe}\" \"%1\"");
                }
                var icon = Path.Combine(AppContext.BaseDirectory, "icons", IconFileOf(progId));
                using var di = prog.CreateSubKey("DefaultIcon");
                di.SetValue(null, File.Exists(icon) ? icon : exe + ",0");
            }

            // Vecchio ProgID unico (versioni precedenti): rimosso.
            try { classes.DeleteSubKeyTree(ProgId, false); } catch { /* ignora */ }

            foreach (var ext in FileFormats.AllExtensions)
            {
                using var key = classes.CreateSubKey(ext);
                key.SetValue(null, ProgIdOf(ext));
                key.SetValue("Content Type", MimeOf(ext));
            }
        }

        // Fa apparire Stilo Office in «Apri con…» anche quando un'altra app è predefinita.
        foreach (var ext in FileFormats.AllExtensions)
        {
            try
            {
                using var with = Registry.CurrentUser.CreateSubKey(
                    $@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{ext}\OpenWithProgids");
                with.SetValue(ProgIdOf(ext), Array.Empty<byte>());
            }
            catch { /* opzionale */ }
        }

        int n = GetStatus().Count(kv => kv.Value);
        return $"Associazioni installate ({n}/{FileFormats.AllExtensions.Length} estensioni) per l'utente corrente.";
    }

    [SupportedOSPlatform("windows")]
    private static string WindowsRemove()
    {
        using (var classes = Registry.CurrentUser.OpenSubKey(@"Software\Classes", writable: true))
        {
            if (classes is not null)
            {
                foreach (var ext in FileFormats.AllExtensions)
                {
                    using var key = classes.OpenSubKey(ext, writable: true);
                    if (key is null) continue;
                    var cur = key.GetValue(null) as string;
                    if (cur is not null && AllProgIds.Contains(cur, StringComparer.OrdinalIgnoreCase))
                    {
                        key.Close();
                        classes.DeleteSubKey(ext, false);
                    }
                }

                foreach (var progId in AllProgIds)
                {
                    try { classes.DeleteSubKeyTree(progId, false); }
                    catch { /* ignora */ }
                }
            }
        }

        foreach (var ext in FileFormats.AllExtensions)
        {
            try
            {
                using var with = Registry.CurrentUser.OpenSubKey(
                    $@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{ext}\OpenWithProgids", writable: true);
                if (with is null) continue;
                foreach (var progId in AllProgIds) with.DeleteValue(progId, false);
            }
            catch { /* opzionale */ }
        }

        return "Associazioni rimosse.";
    }

    // ── Linux ─────────────────────────────────────────────────────────────────────────────

    private static string ApplicationsDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "applications");

    private static string MimeAppsListPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "mimeapps.list");

    private static bool LinuxIsInstalled(string ext)
    {
        var desktop = Path.Combine(ApplicationsDir, DesktopFileName);
        if (!File.Exists(desktop)) return false;

        var list = MimeAppsListPath;
        if (!File.Exists(list)) return false;

        var mime = MimeOf(ext);
        foreach (var line in File.ReadLines(list))
        {
            var t = line.Trim();
            if (t.StartsWith(ext + "=", StringComparison.OrdinalIgnoreCase) &&
                t.Contains("stilo-office.desktop", StringComparison.OrdinalIgnoreCase) &&
                t.Contains(mime, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static string LinuxInstall()
    {
        var exe = ExePath();
        Directory.CreateDirectory(ApplicationsDir);

        var mimes = string.Join(";", FileFormats.AllExtensions.Select(MimeOf)) + ";";
        var desktop = new StringBuilder();
        desktop.AppendLine("[Desktop Entry]");
        desktop.AppendLine("Version=1.0");
        desktop.AppendLine("Type=Application");
        desktop.AppendLine("Name=Stilo Office");
        desktop.AppendLine("Comment=Suite office: Writer, Calc, Presentazioni e Pdf");
        desktop.AppendLine($"Exec=\"{exe}\" %F");
        desktop.AppendLine("Icon=stilo-office");
        desktop.AppendLine("Terminal=false");
        desktop.AppendLine("Categories=Office;TextEditor;Spreadsheet;Presentation;");
        desktop.AppendLine("MimeType=" + mimes);
        desktop.AppendLine("StartupWMClass=StiloOffice");
        desktop.AppendLine("NoDisplay=false");
        File.WriteAllText(Path.Combine(ApplicationsDir, DesktopFileName), desktop.ToString());

        // mimeapps.list: una riga per estensione dentro [Default Applications] e [Added Associations].
        var entries = FileFormats.AllExtensions
            .ToDictionary(ext => ext, ext => $"{MimeOf(ext)};stilo-office.desktop;", StringComparer.OrdinalIgnoreCase);
        MergeMimeAppsList(entries);

        RunBestEffort("update-desktop-database", ApplicationsDir);
        RunBestEffort("update-mime-database", Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "mime"));

        return $"Associazioni installate: {DesktopFileName} + {MimeAppsListPath}.";
    }

    private static string LinuxRemove()
    {
        var desktop = Path.Combine(ApplicationsDir, DesktopFileName);
        if (File.Exists(desktop)) File.Delete(desktop);

        var list = MimeAppsListPath;
        if (File.Exists(list))
        {
            var lines = File.ReadAllLines(list)
                .Select(line => line.Contains("stilo-office.desktop", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : line)
                .Where(line => line is not null)
                .Select(line => line!)
                .ToList();
            File.WriteAllLines(list, lines);
        }

        RunBestEffort("update-desktop-database", ApplicationsDir);
        return "Associazioni rimosse.";
    }

    private static void MergeMimeAppsList(IReadOnlyDictionary<string, string> entries)
    {
        var path = MimeAppsListPath;
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();

        foreach (var section in new[] { "Default Applications", "Added Associations" })
        {
            // Se la sezione non c'è, la crea in fondo.
            int idx = lines.FindIndex(l => l.Trim() == "[" + section + "]");
            if (idx < 0)
            {
                while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[^1])) lines.RemoveAt(lines.Count - 1);
                if (lines.Count > 0) lines.Add("");
                lines.Add("[" + section + "]");
                idx = lines.Count - 1;
            }

            // Fine sezione: la prossima riga che inizia con '['.
            int end = lines.Count;
            for (var i = idx + 1; i < lines.Count; i++)
            {
                if (lines[i].TrimStart().StartsWith('[')) { end = i; break; }
            }

            // Toglie solo le righe di Stilo Office (le altre app restano intatte).
            for (var i = end - 1; i > idx; i--)
            {
                if (lines[i].Contains("stilo-office.desktop", StringComparison.OrdinalIgnoreCase)) lines.RemoveAt(i);
            }

            foreach (var kv in entries) lines.Add(kv.Key + "=" + kv.Value);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, lines);
    }

    private static void RunBestEffort(string fileName, string arguments)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(fileName, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            p?.WaitForExit(4000);
        }
        catch { /* il database potrebbe già essere aggiornato */ }
    }

    // ── macOS ─────────────────────────────────────────────────────────────────────────────

    private static string? FindAppBundle()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (dir.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase)) return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }

    private static bool MacIsInstalled(string ext)
    {
        var plist = MacPlistPath();
        if (plist is null || !File.Exists(plist)) return false;

        var doc = XDocument.Load(plist);
        var array = DictValue(doc, "CFBundleDocumentTypes");
        if (array is null) return false;

        foreach (var dict in array.Elements("dict"))
        {
            if (DictValue(dict, "CFBundleTypeIdentifier")?.Value != BundlePrefix + ext.TrimStart('.')) continue;
            var exts = DictValue(dict, "CFBundleTypeExtensions");
            if (exts?.Elements("string").Any(s => s.Value == ext.TrimStart('.')) == true) return true;
        }
        return false;
    }

    private static string MacInstall()
    {
        var plist = MacPlistPath();
        if (plist is null || !File.Exists(plist))
            return "Stilo Office non è dentro un bundle .app: installa il pacchetto (Fase 8) e riprova.";

        var doc = XDocument.Load(plist);
        var dict0 = doc.Root?.Element("dict");
        if (dict0 is null)
            return "Info.plist non valido: manca il dizionario radice.";

        var array = DictValue(doc, "CFBundleDocumentTypes");
        if (array is null)
        {
            array = new XElement("array");
            dict0.Add(new XElement("key", "CFBundleDocumentTypes"), array);
        }

        // Sostituisce le nostre vecchie voci con quelle attuali.
        foreach (var stale in array.Elements("dict")
                     .Where(d => (DictValue(d, "CFBundleTypeIdentifier")?.Value ?? "").StartsWith(BundlePrefix, StringComparison.Ordinal))
                     .ToList())
        {
            stale.Remove();
        }

        foreach (var ext in FileFormats.AllExtensions)
        {
            var bare = ext.TrimStart('.');
            var entry = new XElement("dict",
                new XElement("key", "CFBundleTypeIdentifier"), new XElement("string", BundlePrefix + bare),
                new XElement("key", "CFBundleTypeName"), new XElement("string", FriendlyNameOf(ext)),
                new XElement("key", "CFBundleTypeExtensions"), new XElement("array", new XElement("string", bare)),
                new XElement("key", "CFBundleTypeRole"), new XElement("string", "Editor"),
                new XElement("key", "LSHandlerRank"), new XElement("string", "Owner"));
            array.Add(entry);
        }

        doc.Save(plist);

        var bundle = FindAppBundle();
        if (bundle is not null)
        {
            RunBestEffort("/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister",
                "-f \"" + bundle + "\"");
        }

        return "Associazioni installate in " + plist + " (" + FileFormats.AllExtensions.Length + " formati).";
    }

    private static string MacRemove()
    {
        var plist = MacPlistPath();
        if (plist is null || !File.Exists(plist))
            return "Nessun bundle .app trovato: nulla da rimuovere.";

        var doc = XDocument.Load(plist);
        var array = DictValue(doc, "CFBundleDocumentTypes");
        if (array is not null)
        {
            foreach (var stale in array.Elements("dict")
                         .Where(d => (DictValue(d, "CFBundleTypeIdentifier")?.Value ?? "").StartsWith(BundlePrefix, StringComparison.Ordinal))
                         .ToList())
            {
                stale.Remove();
            }
            doc.Save(plist);
        }

        var bundle = FindAppBundle();
        if (bundle is not null)
        {
            RunBestEffort("/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister",
                "-f \"" + bundle + "\"");
        }

        return "Associazioni rimosse.";
    }

    private static string? MacPlistPath()
    {
        var bundle = FindAppBundle();
        return bundle is null ? null : Path.Combine(bundle, "Contents", "Info.plist");
    }

    /// <summary>Valore associato a una chiave dentro un &lt;dict&gt; del plist (o dentro il plist radice).</summary>
    private static XElement? DictValue(XDocument doc, string key) =>
        doc.Root is null ? null : DictValue(doc.Root.Element("dict"), key);

    private static XElement? DictValue(XElement? dict, string key)
    {
        if (dict is null) return null;
        XElement? candidate = null;
        foreach (var node in dict.Elements())
        {
            if (candidate is not null) return node;
            if (node.Name.LocalName == "key" && node.Value == key) candidate = node;
        }
        return null;
    }
}
