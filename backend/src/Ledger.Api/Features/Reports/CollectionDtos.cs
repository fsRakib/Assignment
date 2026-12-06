namespace Ledger.Api.Features.Reports;

public record CollectionPaymentDto(
    Guid PaymentId, string ReceiptNumber, Guid StudentId, string StudentName, long Amount, DateTimeOffset ReceivedAt);

public record CollectionReversalDto(
    Guid ReversalId, Guid PaymentId, string ReceiptNumber, Guid StudentId, string StudentName,
    long Amount, string Reason, DateTimeOffset ReversedAt);

/// <param name="Date">The Bangladesh (Asia/Dhaka) calendar day.</param>
/// <param name="NetCollection">Payments received that day minus reversals made that day.</param>
public record DailyCollectionDto(
    Guid BranchId, string BranchName, string Date,
    int PaymentCount, long PaymentsTotal, int ReversalCount, long ReversalsTotal, long NetCollection,
    List<CollectionPaymentDto> Payments, List<CollectionReversalDto> Reversals);
