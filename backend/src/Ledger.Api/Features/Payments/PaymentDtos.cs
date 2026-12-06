namespace Ledger.Api.Features.Payments;

/// <param name="ReceivedAt">ISO-8601. Optional (defaults to now). No offset means Bangladesh time.</param>
public record TakePaymentRequest(long? Amount, Guid? BranchId, string? ReceivedAt);

public record ReceiptDto(
    Guid Id, Guid StudentId, string ReceiptNumber, long Amount, DateTimeOffset ReceivedAt,
    Guid BranchId, string BranchName, long TotalPayable, long TotalPaid, long Due);

public record ReverseRequest(string? Reason);

public record ReversalResultDto(
    Guid Id, Guid PaymentId, string ReceiptNumber, long Amount, string Reason,
    DateTimeOffset ReversedAt, Guid BranchId, long TotalPaid, long Due);
