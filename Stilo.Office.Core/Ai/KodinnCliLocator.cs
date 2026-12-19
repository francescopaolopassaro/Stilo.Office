using System.Runtime.InteropServices;

namespace Stilo.Office.Core.Ai;

/// <summary>
/// Dove sta KodinnCli sul computer. Stilo non lo porta con sé: l'utente lo installa quando lo vuole (vedi
/// <see cref="KodinnCliInstaller"/>) e questa classe lo ritrova in uno di questi posti, nell'ordine:
/// la variabile <c>STILO_KODINNCLI</c>, la cartella di Stilo, la cartella <c>~/.kodinncli</c> (npm, aggiornatore di KodinnCli)
/// e il PATH. Vince la versione più alta nella stessa cartella.
/// </summary>
public static class KodinnCliLocator
{
    public static string ExecutableName => OperatingSystem.IsWindows() ? "KodinnCli.exe" : "KodinnCli";

    /// <summary>Cartella in cui Stilo installa KodinnCli per conto dell'utente.</summary>
    public static string StiloInstallRoot => Path.Combine(AppData.Dir, "ai", "kodinncli");

    /// <summary>Il nome della piattaforma come nel manifesto di KodinnCli: win-x64, linux-arm64, osx-arm64...</summary>
    public static string Rid
    {
        get
        {
            var os = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux";
            var arch = RuntimeInformation.OSArchitecture switch { Architecture.Arm64 => "arm64", _ => "x64" };
            return $"{os}-{arch}";
        }
    }

    /// <summary>Percorso dell'eseguibile, o null se KodinnCli non è installato.</summary>
    public static string? Find(Func<string, string?>? env = null, string? home = null, string? pathVariable = null)
    {
        env ??= Environment.GetEnvironmentVariable;
        var explicitPath = env("STILO_KODINNCLI");
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath)) return explicitPath;

        var own = Newest(StiloInstallRoot);
        if (own is not null) return own;

        home ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var theirs = Newest(Path.Combine(home, ".kodinncli", "versions"));
        if (theirs is not null) return theirs;

        foreach (var dir in (pathVariable ?? env("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim().Trim('"'), ExecutableName);
                if (File.Exists(candidate)) return candidate;
            }
            catch (ArgumentException) { /* voce di PATH non valida */ }
        }
        return null;
    }

    /// <summary>L'eseguibile della versione più alta sotto <paramref name="root"/> (cartelle <c>X.Y.Z/CARTELLA/KodinnCli</c>).</summary>
    internal static string? Newest(string root)
    {
        if (!Directory.Exists(root)) return null;
        return Directory.EnumerateDirectories(root)
            .Select(d => (Dir: d, Version: ParseVersion(Path.GetFileName(d))))
            .Where(x => x.Version is not null)
            .OrderByDescending(x => x.Version)
            .Select(x => Directory.EnumerateFiles(x.Dir, ExecutableName, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2 }).FirstOrDefault())
            .FirstOrDefault(p => p is not null);
    }

    private static Version? ParseVersion(string name)
        => Version.TryParse(name.Split('-')[0], out var v) ? v : null;
}
