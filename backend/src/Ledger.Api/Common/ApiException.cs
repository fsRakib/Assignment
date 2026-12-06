namespace Ledger.Api.Common;

/// <summary>An expected failure that maps to an HTTP status and a message safe to show to users.</summary>
public class ApiException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;

    public static ApiException BadRequest(string message) => new(StatusCodes.Status400BadRequest, message);
    public static ApiException NotFound(string message) => new(StatusCodes.Status404NotFound, message);
    public static ApiException Conflict(string message) => new(StatusCodes.Status409Conflict, message);
    public static ApiException Unprocessable(string message) => new(StatusCodes.Status422UnprocessableEntity, message);
}
