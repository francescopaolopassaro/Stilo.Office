using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Stilo.Office.Core.Ai;
using Xunit;

namespace Stilo.Office.Ai.Tests;

public class ProvidersTests
{
    private const string List = "  spark                desireeia          Spark-X2.6-4B-Q4_K_M.gguf\n* novaroute-ai--qwen-flash openai-compatible  qwen3.6-flash  https://novarouteai.com/v1\n  free-router          free-router        auto\n";

    private const string Kinds =
        "anthropic          kind=anthropic          Anthropic — Claude, direct\n" +
        "openrouter         kind=openai-compatible  OpenRouter — hundreds of models, one key  https://openrouter.ai/api/v1\n" +
        "ollama             kind=ollama             Ollama server — Ollama running on this machine  http://localhost:11434\n" +
        "desireeia          kind=desireeia          DesireeIA — the engine built into KodinnCli, no server\n" +
        "free-router        kind=free-router        Free Router — the free tiers of dozens of providers as one that never stops\n" +
        "openai-compatible  kind=openai-compatible  OpenAI-compatible — any /v1 endpoint\n";

    [Fact]
    public void TheListIsRead_WithTheDefaultAndTheKinds()
    {
        var p = KodinnCliProviders.ParseList(List);
        Assert.Equal(3, p.Count);
        Assert.True(p[1].IsDefault);
        Assert.Equal("https://novarouteai.com/v1", p[1].BaseUrl);
        Assert.True(p[0].IsLocal);
        Assert.Null(p[0].BaseUrl);
        Assert.True(p[2].IsFreeRouter);
        Assert.Equal("auto", p[2].Model);
    }

    [Fact]
    public void TheKindsAreRead_WithUrlsAndTheirNeeds()
    {
        var k = KodinnCliProviders.ParseKinds(Kinds);
        Assert.Equal(6, k.Count);
        Assert.Equal("https://openrouter.ai/api/v1", k[1].BaseUrl);
        Assert.True(k[0].NeedsApiKey);
        Assert.False(k[2].NeedsApiKey);
        Assert.True(k[2].IsLocal);
        Assert.True(k[3].IsLocal);
        Assert.True(k[4].IsFreeRouter);
        Assert.Null(k[5].BaseUrl);
        Assert.Contains("OpenRouter", k[1].Description);
    }

    [Fact]
    public void AddingAProviderBuildsTheArguments_AndTheKeyOnlyThere()
    {
        var a = KodinnCliProviders.AddArguments("my-gpt", "openai-compatible", "gpt-5", "https://api.openai.com/v1", "sk-secret", true);
        Assert.Equal(["provider", "add", "my-gpt", "--kind", "openai-compatible", "--model", "gpt-5", "--base-url", "https://api.openai.com/v1", "--api-key", "sk-secret", "--default"], a);
        var local = KodinnCliProviders.AddArguments("l", "ollama", "m", null, null, false);
        Assert.DoesNotContain("--api-key", local);
        Assert.DoesNotContain("--default", local);
    }

    [Theory]
    [InlineData("My Provider!", "My-Provider")]
    [InlineData("  ", "provider")]
    [InlineData("a/b\\c", "a-b-c")]
    public void ANameIsMadeSafe(string input, string expected) => Assert.Equal(expected, KodinnCliProviders.SafeName(input));
}

public class StreamJsonTests
{
    [Fact]
    public void TheFramesOfARealRunBecomeChatEvents()
    {
        var init = StreamJson.Parse("{\"type\":\"system\",\"subtype\":\"init\",\"session_id\":\"S1\",\"model\":\"x:y\",\"tools\":[]}").Single();
        Assert.Equal((ChatEventKind.Started, "S1", "x:y"), (init.Kind, init.SessionId, init.Model));

        var text = StreamJson.Parse("{\"type\":\"stream_event\",\"event\":{\"type\":\"content_block_delta\",\"delta\":{\"type\":\"text_delta\",\"text\":\"Ciao\"}}}").Single();
        Assert.Equal((ChatEventKind.Text, "Ciao"), (text.Kind, text.Text));

        var think = StreamJson.Parse("{\"type\":\"stream_event\",\"event\":{\"type\":\"content_block_delta\",\"delta\":{\"type\":\"thinking_delta\",\"thinking\":\"hm\"}}}").Single();
        Assert.Equal(ChatEventKind.Thinking, think.Kind);

        var tool = StreamJson.Parse("{\"type\":\"assistant\",\"message\":{\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\"x\"},{\"type\":\"tool_use\",\"id\":\"t\",\"name\":\"read_file\",\"input\":{\"path\":\"C:\\\\a.docx\"}}]}}").Single();
        Assert.Equal((ChatEventKind.ToolUse, "read_file", "C:\\a.docx", "t"), (tool.Kind, tool.Tool, tool.Text, tool.ToolId));

        var res = StreamJson.Parse("{\"type\":\"user\",\"message\":{\"content\":[{\"type\":\"tool_result\",\"tool_use_id\":\"t\",\"content\":\"...\",\"is_error\":true}]}}").Single();
        Assert.True(res.IsError);
        Assert.Equal("t", res.ToolId);

        var fin = StreamJson.Parse("{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":false,\"result\":\"fatto\",\"session_id\":\"S1\",\"usage\":{\"input_tokens\":100,\"output_tokens\":7}}").Single();
        Assert.Equal((ChatEventKind.Finished, "fatto", "S1", 100L, 7L), (fin.Kind, fin.Text, fin.SessionId, fin.InputTokens, fin.OutputTokens));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{broken")]
    [InlineData("{\"type\":\"rate_limit_event\"}")]
    public void WhatTheChatDoesNotNeedIsIgnored(string line) => Assert.Empty(StreamJson.Parse(line));
}

public class ChatArgumentsTests
{
    [Fact]
    public void ARequestResumesTheConversation_AndNamesTheProviderAndPermission()
    {
        var chat = new KodinnCliChat("kodinn", Path.GetTempPath()) { Provider = "free-router", Permission = AiPermission.Edits };
        var first = chat.BuildArguments("ciao", null);
        Assert.Equal(["-p", "ciao"], first.Take(2));
        Assert.DoesNotContain("--resume", first);
        Assert.Contains("stream-json", first);
        Assert.Equal("free-router", first[first.ToList().IndexOf("--model") + 1]);
        Assert.Equal("acceptEdits", first[first.ToList().IndexOf("--permission-mode") + 1]);
        Assert.DoesNotContain("--dangerously-skip-permissions", first);
    }

    [Fact]
    public void TheBuiltInAskToolIsNeverOffered_QuestionsGoThroughTheDockCards()
    {
        var args = new KodinnCliChat("kodinn", Path.GetTempPath()).BuildArguments("x", null);
        var i = args.ToList().IndexOf("--disallowed-tools");
        Assert.True(i >= 0);
        Assert.Equal("ask", args[i + 1]);   // l'unico strumento tolto: le domande passano dalle schede della dock; tutto il resto resta a KodinnCli
    }

    [Fact]
    public void FullPermissionIsAnExplicitChoice_AskIsTheDefault()
    {
        var chat = new KodinnCliChat("kodinn", Path.GetTempPath());
        Assert.DoesNotContain("--permission-mode", chat.BuildArguments("x", null));
        chat.Permission = AiPermission.Full;
        var a = chat.BuildArguments("x", null);
        Assert.Equal("bypassPermissions", a[a.ToList().IndexOf("--permission-mode") + 1]);
    }

    [Fact]
    public void LaunchedFromStilo_KodinnHasFullPermissionsByDefault_AndAllToolsStayAvailable()
    {
        Assert.Equal(AiPermission.Full, new AiSettings().Permission);
        var chat = new KodinnCliChat("kodinn", Path.GetTempPath()) { Permission = AiPermission.Ask, SystemPrompt = "usa gli strumenti di Stilo" };
        var ask = chat.BuildArguments("x", null);
        Assert.DoesNotContain("--tools", ask);   // «--tools» nasconderebbe anche gli strumenti MCP di Stilo
        Assert.Contains("usa gli strumenti di Stilo", ask);
        chat.Permission = AiPermission.Full;
        var full = chat.BuildArguments("x", null);
        Assert.DoesNotContain("--tools", full);
        Assert.Equal("ask", full[full.ToList().IndexOf("--disallowed-tools") + 1]);
    }

    [Fact]
    public void TheStiloServerReachesKodinnCliThroughAFile_NeverTheCommandLine()
    {
        var json = KodinnCliChat.McpConfigJson("http://127.0.0.1:8765/mcp", "so_token");
        Assert.Contains("\"stilo-office\"", json);
        Assert.Contains("Bearer so_token", json);
        var chat = new KodinnCliChat("kodinn", Path.GetTempPath()) { StiloMcp = ("http://127.0.0.1:8765/mcp", "so_token") };
        var args = chat.BuildArguments("x", "C:\\temp\\mcp.json");
        Assert.DoesNotContain(args, a => a.Contains("so_token"));
        Assert.Equal("C:\\temp\\mcp.json", args[args.ToList().IndexOf("--mcp-config") + 1]);
        Assert.Equal("Read,Glob,Grep,mcp__stilo-office", args[args.ToList().IndexOf("--allowed-tools") + 1]);   // senza questo KodinnCli rifiuta gli strumenti di Stilo
        var plain = new KodinnCliChat("kodinn", Path.GetTempPath()).BuildArguments("x", null);
        Assert.Equal("Read,Glob,Grep", plain[plain.ToList().IndexOf("--allowed-tools") + 1]);   // allegati leggibili, ma niente strumenti di Stilo senza server MCP
    }
}

public class LocatorTests
{
    [Fact]
    public void TheNewestVersionWins_AndThePathIsTheLastResort()
    {
        var home = Directory.CreateTempSubdirectory().FullName;
        try
        {
            foreach (var v in new[] { "0.9.9", "0.9.10" })
            {
                var d = Directory.CreateDirectory(Path.Combine(home, ".kodinncli", "versions", v, "KodinnCli-" + v)).FullName;
                File.WriteAllText(Path.Combine(d, KodinnCliLocator.ExecutableName), "x");
            }
            var found = KodinnCliLocator.Find(_ => null, home, "");
            Assert.Contains("0.9.10", found);
            Assert.Null(KodinnCliLocator.Find(_ => null, Path.Combine(home, "nobody"), ""));
        }
        finally { Directory.Delete(home, true); }
    }

    [Fact]
    public void AnExplicitPathWins()
    {
        var f = Path.GetTempFileName();
        try { Assert.Equal(f, KodinnCliLocator.Find(k => k == "STILO_KODINNCLI" ? f : null, "", "")); }
        finally { File.Delete(f); }
    }
}

public class InstallerTests
{
    private sealed class FakeHandler(Func<string, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(respond(request.RequestUri!.ToString()));
    }

    private static (byte[] Zip, string Sha) MakeZip(string exeName)
    {
        using var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            using (var w = new StreamWriter(z.CreateEntry("KodinnCli-1.2.3-test/" + exeName).Open())) w.Write("binary");
        var bytes = ms.ToArray();
        return (bytes, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    private static string Manifest(string sha, string url = "https://example.com/p.zip") =>
        $"{{\"version\":\"1.2.3\",\"files\":{{\"win-x64\":{{\"name\":\"p.zip\",\"url\":\"{url}\",\"sha256\":\"{sha}\",\"size\":10}}}}}}";

    [Fact]
    public void TheManifestOfThisSystemIsRead()
    {
        var r = KodinnCliInstaller.ParseManifest(Manifest(new string('a', 64)), "win-x64");
        Assert.Equal(("1.2.3", "p.zip"), (r.Version, r.FileName));
        Assert.Throws<InvalidDataException>(() => KodinnCliInstaller.ParseManifest(Manifest(new string('a', 64)), "osx-arm64"));
    }

    [Theory]
    [InlineData("http://example.com/p.zip", 64)]   // senza https
    [InlineData("https://example.com/p.zip", 10)]  // impronta troppo corta
    public void AManifestWithoutHttpsOrAHashIsRefused(string url, int hashLength)
        => Assert.Throws<InvalidDataException>(() => KodinnCliInstaller.ParseManifest(Manifest(new string('b', hashLength), url), "win-x64"));

    [Fact]
    public async Task ItDownloadsVerifiesAndInstalls_ThenTheLocatorFindsIt()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var (zip, sha) = MakeZip(KodinnCliLocator.ExecutableName);
            var http = new HttpClient(new FakeHandler(u => u.EndsWith("latest.json")
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Manifest(sha)) }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) }));
            var installer = new KodinnCliInstaller(http, root, "win-x64");
            var release = await installer.LatestAsync(["https://example.com/latest.json"]);
            var exe = await installer.InstallAsync(release);
            Assert.True(File.Exists(exe));
            Assert.Equal(exe, KodinnCliLocator.Newest(root));
            Assert.Empty(Directory.GetDirectories(root, ".install-*"));   // nessuna cartella temporanea resta
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task AFileWhoseHashDiffersIsNeverInstalled()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var (zip, _) = MakeZip(KodinnCliLocator.ExecutableName);
            var http = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) }));
            var installer = new KodinnCliInstaller(http, root, "win-x64");
            var release = new KodinnCliRelease("1.2.3", "https://example.com/p.zip", new string('0', 64), 0, "p.zip");
            await Assert.ThrowsAsync<InvalidDataException>(() => installer.InstallAsync(release));
            Assert.Empty(Directory.GetDirectories(root));
            Assert.Null(KodinnCliLocator.Newest(root));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task WhenTheFirstManifestFails_TheSecondIsTried()
    {
        var (zip, sha) = MakeZip("x");
        var http = new HttpClient(new FakeHandler(u => u.Contains("down")
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Manifest(sha)) }));
        var r = await new KodinnCliInstaller(http, Path.GetTempPath(), "win-x64").LatestAsync(["https://down.example/latest.json", "https://up.example/latest.json"]);
        Assert.Equal("1.2.3", r.Version);
    }
}

/// <summary>Prova con KodinnCli vero e un modello vero; parte solo con STILO_AI_LIVE=1 (usa la rete e un provider configurato).</summary>
public class LiveTests
{
    [Fact]
    public async Task ARealConversationStreamsAndResumes()
    {
        if (Environment.GetEnvironmentVariable("STILO_AI_LIVE") != "1") return;
        var exe = KodinnCliLocator.Find() ?? throw new InvalidOperationException("KodinnCli non trovato");
        var chat = new KodinnCliChat(exe, Path.GetTempPath());
        var texts = new System.Text.StringBuilder(); ChatEvent? fin = null; var started = false;
        await foreach (var e in chat.SendAsync("Ricorda questa parola: ARANCIO. Rispondi solo: ok"))
        { if (e.Kind == ChatEventKind.Started) started = true; if (e.Kind == ChatEventKind.Text) texts.Append(e.Text); if (e.Kind == ChatEventKind.Finished) fin = e; }
        Assert.True(started);
        Assert.NotNull(fin); Assert.False(fin!.IsError, fin.Text);
        Assert.NotNull(chat.SessionId);
        var id = chat.SessionId;
        var second = new System.Text.StringBuilder();
        await foreach (var e in chat.SendAsync("Quale parola ti avevo chiesto di ricordare? Rispondi con la sola parola."))
            if (e.Kind == ChatEventKind.Finished) second.Append(e.Text);
        Assert.NotNull(chat.SessionId);   // KodinnCli dà un id nuovo a ogni ripresa: la chat adotta sempre l'ultimo
        Assert.Contains("ARANCIO", second.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
