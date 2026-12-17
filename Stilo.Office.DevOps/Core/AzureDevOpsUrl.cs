using System.Collections;
using System.Globalization;
using System.Text;

namespace Stilo.Office.DevOps;

internal static class AzureDevOpsUrl
{
    public static string BuildRoute(string? routeTemplate, IReadOnlyDictionary<string, string> routeValues)
    {
        if (string.IsNullOrEmpty(routeTemplate))
        {
            return string.Empty;
        }

        var segments = routeTemplate.Split('/');
        var builder = new StringBuilder();

        foreach (var segment in segments)
        {
            if (segment.Length > 1 && segment[0] == '{' && segment[segment.Length - 1] == '}')
            {
                var name = segment.Substring(1, segment.Length - 2);
                if (name.StartsWith("*", StringComparison.Ordinal))
                {
                    name = name.Substring(1);
                }

                if (!routeValues.TryGetValue(name, out var value))
                {
                    continue;
                }

                builder.Append('/').Append(value);
            }
            else
            {
                builder.Append('/').Append(segment);
            }
        }

        return builder.ToString().TrimStart('/');
    }

    public static string BuildQuery(IReadOnlyDictionary<string, object?>? queryParameters)
    {
        if (queryParameters is null || queryParameters.Count == 0)
        {
            return string.Empty;
        }

        var parts = new List<string>();

        foreach (var pair in queryParameters)
        {
            if (pair.Value is null)
            {
                continue;
            }

            if (pair.Value is IEnumerable enumerable and not string)
            {
                foreach (var item in enumerable)
                {
                    if (item is null)
                    {
                        continue;
                    }

                    parts.Add(FormatQueryPair(pair.Key, item));
                }
            }
            else
            {
                parts.Add(FormatQueryPair(pair.Key, pair.Value));
            }
        }

        return parts.Count == 0 ? string.Empty : "?" + string.Join("&", parts);
    }

    public static string EncodeRouteValue(object? value)
    {
        return Uri.EscapeDataString(ToText(value));
    }

    public static string ToText(object? value)
    {
        return value switch
        {
            null => string.Empty,
            string text => text,
            bool flag => flag ? "true" : "false",
            DateTimeOffset offset => offset.ToString("yyyy-MM-ddTHH:mm:ss.fffffffK", CultureInfo.InvariantCulture),
            DateTime dateTime => dateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffffK", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
    }

    private static string FormatQueryPair(string key, object value)
    {
        return string.Concat(Uri.EscapeDataString(key), "=", Uri.EscapeDataString(ToText(value)));
    }
}
