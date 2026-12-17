using System.Globalization;
using System.Text.RegularExpressions;

namespace Stilo.Office.DevOps;

/// <summary>Negoziazione della versione API, equivalente a Client._negotiate_request_version del Python.</summary>
internal static partial class AzureDevOpsVersionNegotiator
{
    [GeneratedRegex(@"^(\d+(\.\d)?)(-preview(\.(\d+))?)?")]
    private static partial Regex VersionPattern();

    /// <summary>Restituisce la versione da inviare, oppure null se il server non supporta piu' la risorsa.</summary>
    public static string? Negotiate(ApiResourceLocation? location, string? version)
    {
        if (location is null || version is null)
        {
            return version;
        }

        var match = VersionPattern().Match(version);
        if (!match.Success)
        {
            return version;
        }

        var requested = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);

        if (location.MinVersion is { } min && min > requested)
        {
            return null;
        }

        if (location.MaxVersion is { } max && max < requested)
        {
            var negotiated = Format(max);
            if (double.TryParse(location.ReleasedVersion, NumberStyles.Float, CultureInfo.InvariantCulture, out var released) && released < max)
            {
                negotiated += "-preview";
            }

            return negotiated;
        }

        var result = match.Groups[1].Value;
        if (match.Groups[3].Success)
        {
            result += "-preview";
            if (match.Groups[5].Success)
            {
                var requestedRevision = int.Parse(match.Groups[5].Value, CultureInfo.InvariantCulture);
                var revision = location.ResourceVersion is { } supported && supported < requestedRevision ? supported : requestedRevision;
                result += "." + revision.ToString(CultureInfo.InvariantCulture);
            }
        }

        return result;
    }

    public static string Format(double version)
    {
        var text = version.ToString("0.0#######", CultureInfo.InvariantCulture);
        return text;
    }
}
