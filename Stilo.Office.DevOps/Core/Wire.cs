using System.Collections;

namespace Stilo.Office.DevOps;

/// <summary>Piccoli aiuti usati dal codice generato per costruire route, query e intestazioni.</summary>
public static class Wire
{
    /// <summary>Aggiunge un valore di route (codificato) se non nullo.</summary>
    public static void Route(IDictionary<string, string> route, string key, object? value)
    {
        if (value is not null)
        {
            route[key] = AzureDevOpsUrl.EncodeRouteValue(value);
        }
    }

    public static void Query(IDictionary<string, object?> query, string key, object? value)
    {
        if (value is not null)
        {
            query[key] = value;
        }
    }

    public static void Header(IDictionary<string, string> headers, string key, object? value)
    {
        if (value is not null)
        {
            string text = AzureDevOpsUrl.ToText(value);
            if (text.AsSpan().IndexOfAny('\r', '\n') >= 0)
            {
                throw new ArgumentException($"Header '{key}' contains a line break.");
            }

            headers[key] = text;
        }
    }

    /// <summary>Valore (testo) di un'intestazione della risposta, null se assente.</summary>
    public static string? HeaderText(HttpResponseMessage response, string name)
    {
        return response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
    }

    /// <summary>Tutti i valori di un'intestazione della risposta, null se assente.</summary>
    public static List<string>? HeaderList(HttpResponseMessage response, string name)
    {
        return response.Headers.TryGetValues(name, out var values) ? values.ToList() : null;
    }

    /// <summary>Unisce una lista con il separatore richiesto dal servizio (null se la lista e' nulla).</summary>
    public static string? Join(string separator, IEnumerable? values)
    {
        if (values is null)
        {
            return null;
        }

        var parts = new List<string>();
        foreach (var item in values)
        {
            if (item is not null)
            {
                parts.Add(AzureDevOpsUrl.ToText(item));
            }
        }

        return string.Join(separator, parts);
    }
}
