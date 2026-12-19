using System.Text;
using System.Text.Json;

namespace Stilo.Office.App.Views.Ai;

/// <summary>
/// Legge il JSON che scrivono i modelli, che spesso è «quasi» JSON: chiavi senza virgolette, apici singoli, virgole finali, commenti.
/// Prima prova il JSON vero; solo se fallisce lo ripulisce, senza toccare mai il contenuto dei testi.
/// </summary>
internal static class LooseJson
{
    private static readonly JsonDocumentOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    public static JsonDocument Parse(string text)
    {
        try { return JsonDocument.Parse(text, Lenient); }
        catch (JsonException) { return JsonDocument.Parse(Repair(text), Lenient); }
    }

    private static string Repair(string s)
    {
        var sb = new StringBuilder(s.Length + 16);
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '"' || c == '\'')
            {
                // un testo: lo copio per intero (con apici singoli lo riscrivo tra doppi), rispettando i caratteri di escape
                var quote = c; sb.Append('"'); i++;
                for (; i < s.Length && s[i] != quote; i++)
                {
                    if (s[i] == '\\' && i + 1 < s.Length) { sb.Append(s[i]).Append(s[++i]); continue; }
                    if (quote == '\'' && s[i] == '"') { sb.Append("\\\""); continue; }
                    if (s[i] == '\n') { sb.Append("\\n"); continue; }
                    if (s[i] == '\r') continue;
                    sb.Append(s[i]);
                }
                sb.Append('"');
                continue;
            }
            if (char.IsLetter(c) || c == '_')
            {
                var j = i; while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
                var k = j; while (k < s.Length && char.IsWhiteSpace(s[k])) k++;
                var word = s[i..j];
                if (k < s.Length && s[k] == ':') sb.Append('"').Append(word).Append('"');   // chiave senza virgolette
                else sb.Append(word);                                                        // true, false, null
                i = j - 1; continue;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
}
