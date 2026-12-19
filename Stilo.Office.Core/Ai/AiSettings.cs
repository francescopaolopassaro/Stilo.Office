using System.Text.Json;

namespace Stilo.Office.Core.Ai;

/// <summary>
/// Le scelte dell'utente per l'assistente, in <c>ai.json</c> nella cartella dati di Stilo. Qui NON c'è nessuna chiave API né token:
/// le chiavi dei provider le tiene KodinnCli nel suo archivio cifrato, il token MCP sta nelle impostazioni MCP di Stilo.
/// </summary>
public sealed class AiSettings
{
    public static AiSettings Instance { get; } = Load();

    /// <summary>Il provider scelto per la chat (nome in KodinnCli); vuoto = quello predefinito di KodinnCli.</summary>
    public string Provider { get; set; } = "";

    /// <summary>Cosa può fare KodinnCli senza chiedere (non c'è nessuno a rispondere nel terminale). Lanciato da Stilo ha i permessi totali: il controllo umano sta nei passi della dock e nella conferma delle scritture di Stilo (MCP).</summary>
    public AiPermission Permission { get; set; } = AiPermission.Full;

    /// <summary>La dock era aperta all'ultima chiusura.</summary>
    public bool DockOpen { get; set; }

    private static string PathOf => AppData.File("ai.json");

    private static AiSettings Load()
    {
        try
        {
            if (File.Exists(PathOf)) return JsonSerializer.Deserialize<AiSettings>(File.ReadAllText(PathOf)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { /* file rovinato: si riparte dai predefiniti */ }
        return new();
    }

    public void Save()
    {
        try { File.WriteAllText(PathOf, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* non bloccare l'app per una preferenza */ }
    }
}
