namespace Ledger.Api.Common;

/// <summary>Stable, machine-readable error identifiers. Clients branch on these, never on the message text.</summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string InvalidBody = "invalid_body";
    public const string InvalidReference = "invalid_reference";
    public const string NotFound = "not_found";
    public const string StudentNotFound = "student_not_found";
    public const string PaymentNotFound = "payment_not_found";
    public const string BranchNotFound = "branch_not_found";
    public const string CourseNotFound = "course_not_found";
    public const string Conflict = "conflict";
    public const string DuplicateName = "duplicate_name";
    public const string AlreadyReversed = "already_reversed";
    public const string IdempotencyKeyReused = "idempotency_key_reused";
    public const string RuleViolation = "rule_violation";
    public const string DueExceeded = "due_exceeded";
    public const string NothingDue = "nothing_due";
    public const string FutureReceivedAt = "future_received_at";
    public const string BranchLimitReached = "branch_limit_reached";
    public const string ReceiptNumbersExhausted = "receipt_numbers_exhausted";
    public const string ServerError = "server_error";
}

/// <summary>
/// An expected failure: an HTTP status, a stable <see cref="Code"/> for programs, and a message that is
/// already written for the person using the app.
/// </summary>
public class ApiException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;

    public static ApiException BadRequest(string message, string code = ErrorCodes.ValidationFailed) =>
        new(StatusCodes.Status400BadRequest, code, message);
    public static ApiException NotFound(string message, string code = ErrorCodes.NotFound) =>
        new(StatusCodes.Status404NotFound, code, message);
    public static ApiException Conflict(string message, string code = ErrorCodes.Conflict) =>
        new(StatusCodes.Status409Conflict, code, message);
    public static ApiException Unprocessable(string message, string code = ErrorCodes.RuleViolation) =>
        new(StatusCodes.Status422UnprocessableEntity, code, message);
}
