using System.Net;

namespace Stilo.Office.DevOps;

public class AzureDevOpsException : Exception
{
    public AzureDevOpsException(string message)
        : base(message)
    {
    }

    public AzureDevOpsException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

public class AzureDevOpsRequestException : AzureDevOpsException
{
    public AzureDevOpsRequestException(string message, HttpStatusCode statusCode, string? responseContent)
        : base(message)
    {
        StatusCode = statusCode;
        ResponseContent = responseContent;
    }

    public AzureDevOpsRequestException(string message, HttpStatusCode statusCode, string? responseContent, Exception? innerException)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        ResponseContent = responseContent;
    }

    public HttpStatusCode StatusCode { get; }

    public string? ResponseContent { get; }
}

public sealed class AzureDevOpsAuthenticationException : AzureDevOpsRequestException
{
    public AzureDevOpsAuthenticationException(string message, HttpStatusCode statusCode, string? responseContent)
        : base(message, statusCode, responseContent)
    {
    }
}

public sealed class AzureDevOpsServiceException : AzureDevOpsRequestException
{
    public AzureDevOpsServiceException(WrappedException exception, HttpStatusCode statusCode, string? responseContent)
        : base(exception.Message ?? "The Azure DevOps service returned an error.", statusCode, responseContent)
    {
        ExceptionId = exception.ExceptionId;
        TypeName = exception.TypeName;
        TypeKey = exception.TypeKey;
        ErrorCode = exception.ErrorCode;
        EventId = exception.EventId;
        CustomProperties = exception.CustomProperties;
        Inner = exception.InnerException;
    }

    public string? ExceptionId { get; }

    public string? TypeName { get; }

    public string? TypeKey { get; }

    public int? ErrorCode { get; }

    public int? EventId { get; }

    public IReadOnlyDictionary<string, object?>? CustomProperties { get; }

    public WrappedException? Inner { get; }
}
