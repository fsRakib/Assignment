using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ledger.Api.Common;

/// <summary>
/// Turns every failure into an RFC 7807 problem response whose `detail` is a message a
/// cashier can read. Nothing leaks stack traces; unknown errors become a generic 500.
/// </summary>
public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        var (status, detail) = Map(ex);
        if (status >= 500) logger.LogError(ex, "Unhandled error on {Path}", ctx.Request.Path);

        ctx.Response.StatusCode = status;
        await ctx.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = ReasonPhrase(status),
            Detail = detail,
        }, ct);
        return true;
    }

    private static (int, string) Map(Exception ex) => ex switch
    {
        ApiException api => (api.Status, api.Message),
        BadHttpRequestException => (400, "The request body is missing or not valid. Check the values and try again."),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
            (409, "That record already exists."),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } =>
            (400, "A referenced record does not exist."),
        _ => (500, "Something went wrong on the server. Please try again."),
    };

    private static string ReasonPhrase(int status) => status switch
    {
        400 => "Bad request", 404 => "Not found", 409 => "Conflict",
        422 => "Unprocessable request", _ => "Server error",
    };
}
