using System.Text.Json.Serialization;

namespace Stilo.Office.DevOps;

public class ApiResourceLocation
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("area")]
    public string? Area { get; set; }

    [JsonPropertyName("resourceName")]
    public string? ResourceName { get; set; }

    [JsonPropertyName("routeTemplate")]
    public string? RouteTemplate { get; set; }

    [JsonPropertyName("resourceVersion")]
    public int? ResourceVersion { get; set; }

    [JsonPropertyName("minVersion")]
    public double? MinVersion { get; set; }

    [JsonPropertyName("maxVersion")]
    public double? MaxVersion { get; set; }

    [JsonPropertyName("releasedVersion")]
    public string? ReleasedVersion { get; set; }
}

public class ResourceAreaInfo
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("locationUrl")]
    public string? LocationUrl { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public class VssJsonCollectionWrapper<T>
{
    [JsonPropertyName("count")]
    public int? Count { get; set; }

    [JsonPropertyName("value")]
    public T? Value { get; set; }
}

public class WrappedException
{
    [JsonPropertyName("$id")]
    public string? ExceptionId { get; set; }

    [JsonPropertyName("innerException")]
    public WrappedException? InnerException { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("typeName")]
    public string? TypeName { get; set; }

    [JsonPropertyName("typeKey")]
    public string? TypeKey { get; set; }

    [JsonPropertyName("errorCode")]
    public int? ErrorCode { get; set; }

    [JsonPropertyName("eventId")]
    public int? EventId { get; set; }

    [JsonPropertyName("customProperties")]
    public IReadOnlyDictionary<string, object?>? CustomProperties { get; set; }
}

public class ServerSystemException
{
    [JsonPropertyName("ClassName")]
    public string? ClassName { get; set; }

    [JsonPropertyName("Message")]
    public string? Message { get; set; }

    [JsonPropertyName("InnerException")]
    public ServerSystemException? InnerException { get; set; }
}

public class ImproperException
{
    [JsonPropertyName("Message")]
    public string? Message { get; set; }
}

