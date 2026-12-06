using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ledger.Api.Common;

/// <summary>
/// Turns every failure into an RFC 7807 problem response: `detail` is a message a cashier can read and
/// `code` is a stable identifier for programs. No stack traces leak; unknown errors become a generic 500.
/// </summary>
public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        var (status, code, detail) = Map(ex);
        if (status >= 500) logger.LogError(ex, "Unhandled error on {Method} {Path}", ctx.Request.Method, ctx.Request.Path);

        ctx.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Title = ReasonPhrase(status), Detail = detail };
        problem.Extensions["code"] = code;
        await ctx.Response.WriteAsJsonAsync(problem, ct);
        return true;
    }

    private static (int Status, string Code, string Detail) Map(Exception ex) => ex switch
    {
        ApiException api => (api.Status, api.Code, api.Message),
        BadHttpRequestException => (400, ErrorCodes.InvalidBody, "The request body is missing or not valid. Check the values and try again."),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
            (409, ErrorCodes.Conflict, "That record already exists."),
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } =>
            (400, ErrorCodes.InvalidReference, "A referenced record does not exist."),
        _ => (500, ErrorCodes.ServerError, "Something went wrong on the server. Please try again."),
    };

    private static string ReasonPhrase(int status) => status switch
    {
        400 => "Bad request", 404 => "Not found", 409 => "Conflict",
        422 => "Unprocessable request", _ => "Server error",
    };
}
