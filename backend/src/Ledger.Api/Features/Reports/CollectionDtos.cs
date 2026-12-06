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

public record ProgramDueDto(Guid ProgramId, string ProgramName, int StudentCount, long TotalPayable, long TotalPaid, long TotalDue);

/// <summary>Outstanding due of every student enrolled at a branch, split by program.</summary>
public record BranchDueReportDto(Guid BranchId, string BranchName, int StudentCount, long TotalDue, List<ProgramDueDto> Programs);
