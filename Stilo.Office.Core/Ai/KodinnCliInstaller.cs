using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Stilo.Office.Core.Ai;

/// <summary>Una versione di KodinnCli pubblicata, per questo sistema.</summary>
public sealed record KodinnCliRelease(string Version, string Url, string Sha256, long Size, string FileName);

/// <summary>
/// Installa KodinnCli SU RICHIESTA dell'utente: legge il manifesto pubblicato (<c>latest.json</c>), scarica il pacchetto del suo sistema,
/// ne verifica l'impronta SHA-256 PRIMA di estrarlo, e lo mette in <see cref="KodinnCliLocator.StiloInstallRoot"/>. Non serve
/// l'amministratore né .NET. Se qualcosa non va non resta una cartella a metà: si estrae in una cartella temporanea e si sposta alla fine.
/// </summary>
public sealed class KodinnCliInstaller(HttpClient? http = null, string? installRoot = null, string? rid = null)
{
    /// <summary>Il manifesto sul sito di KodinnCli e la sua copia su GitHub, nell'ordine in cui si provano.</summary>
    public static readonly string[] ManifestUrls =
    [
        "https://www.digitalsolutions.it/downloads/kodinncli/latest.json",
        "https://raw.githubusercontent.com/francescopaolopassaro/kodinn-agent/main/latest.json",
    ];

    private readonly HttpClient _http = http ?? new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
    private readonly string _root = installRoot ?? KodinnCliLocator.StiloInstallRoot;
    private readonly string _rid = rid ?? KodinnCliLocator.Rid;

    /// <summary>La versione da installare per questo sistema, dal primo manifesto raggiungibile.</summary>
    public async Task<KodinnCliRelease> LatestAsync(IEnumerable<string>? manifestUrls = null, CancellationToken ct = default)
    {
        Exception? last = null;
        foreach (var url in manifestUrls ?? ManifestUrls)
        {
            try
            {
                var json = await _http.GetStringAsync(url, ct).ConfigureAwait(false);
                return ParseManifest(json, _rid);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidDataException) { last = ex; if (ct.IsCancellationRequested) throw; }
        }
        throw new InvalidOperationException("Non riesco a leggere l'elenco delle versioni di KodinnCli: " + last?.Message, last);
    }

    /// <summary>Legge il manifesto e prende il pacchetto di <paramref name="rid"/>. Rifiuta un indirizzo che non sia https o un'impronta mancante.</summary>
    public static KodinnCliRelease ParseManifest(string json, string rid)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var version = root.GetProperty("version").GetString() ?? throw new InvalidDataException("versione mancante");
        if (!root.GetProperty("files").TryGetProperty(rid, out var f))
            throw new InvalidDataException($"KodinnCli non ha un pacchetto per questo sistema ({rid}).");
        var url = f.GetProperty("url").GetString() ?? "";
        var sha = f.GetProperty("sha256").GetString() ?? "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) throw new InvalidDataException("l'indirizzo del pacchetto non è https");
        if (sha.Length != 64 || !sha.All(Uri.IsHexDigit)) throw new InvalidDataException("impronta SHA-256 mancante o non valida");
        // Il nome del file viene dal manifesto: si usa solo il nome, mai un percorso.
        var name = Path.GetFileName(f.GetProperty("name").GetString() ?? "");
        if (name.Length == 0) throw new InvalidDataException("nome del pacchetto mancante");
        return new KodinnCliRelease(version, url, sha.ToLowerInvariant(), f.TryGetProperty("size", out var s) && s.TryGetInt64(out var n) ? n : 0, name);
    }

    /// <summary>Scarica, verifica ed estrae. Restituisce il percorso dell'eseguibile. <paramref name="progress"/> riceve 0..1.</summary>
    public async Task<string> InstallAsync(KodinnCliRelease release, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(_root);
        var work = Path.Combine(_root, ".install-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        try
        {
            var archive = Path.Combine(work, release.FileName);
            await DownloadAsync(release, archive, progress, ct).ConfigureAwait(false);

            var actual = await Sha256Async(archive, ct).ConfigureAwait(false);
            if (!actual.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("L'impronta del file scaricato non coincide con quella pubblicata: non lo installo.");

            var extracted = Path.Combine(work, "x");
            Directory.CreateDirectory(extracted);
            if (release.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                ZipFile.ExtractToDirectory(archive, extracted);
            else
            {
                await using var gz = new GZipStream(File.OpenRead(archive), CompressionMode.Decompress);
                await TarFile.ExtractToDirectoryAsync(gz, extracted, overwriteFiles: true, ct).ConfigureAwait(false);
            }

            var exe = Directory.EnumerateFiles(extracted, KodinnCliLocator.ExecutableName, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 }).FirstOrDefault()
                ?? throw new InvalidDataException("Nel pacchetto non c'è l'eseguibile di KodinnCli.");
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(exe, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

            var target = Path.Combine(_root, release.Version);
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.Move(Path.GetDirectoryName(exe)!, target);   // la cartella che contiene l'eseguibile (con i suoi file accanto)
            progress?.Report(1);
            return Path.Combine(target, KodinnCliLocator.ExecutableName);
        }
        finally { try { Directory.Delete(work, true); } catch { } }
    }

    /// <summary>Toglie una versione installata da Stilo (solo quelle nella cartella di Stilo; mai quelle di npm o del sistema).</summary>
    public void Uninstall()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private async Task DownloadAsync(KodinnCliRelease release, string path, IProgress<double>? progress, CancellationToken ct)
    {
        using var response = await _http.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? release.Size;
        await using var src = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var dst = File.Create(path);
        var buffer = new byte[128 * 1024];
        long done = 0; int n;
        while ((n = await src.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            await dst.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
            done += n;
            if (total > 0) progress?.Report(Math.Min(0.95, (double)done / total));
        }
    }

    internal static async Task<string> Sha256Async(string path, CancellationToken ct)
    {
        await using var s = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(s, ct).ConfigureAwait(false)).ToLowerInvariant();
    }
}
