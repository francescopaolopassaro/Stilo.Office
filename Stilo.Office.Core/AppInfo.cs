using System.Reflection;

namespace Stilo.Office.Core;

/// <summary>Versione di Stilo Office (da <c>&lt;Version&gt;</c> del csproj dell'app: 0.1.0-beta → «0.1.0 beta»).</summary>
public static class AppInfo
{
    public static string Version { get; } = Read();

    private static string Read()
    {
        var asm = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        var v = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? asm.GetName().Version?.ToString(3) ?? "0.1.0";
        var plus = v.IndexOf('+');
        if (plus >= 0) v = v[..plus];
        return v.Replace('-', ' ');
    }
}
