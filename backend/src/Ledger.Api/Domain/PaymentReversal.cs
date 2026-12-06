namespace Ledger.Api.Domain;

public class PaymentReversal
{
    public Guid Id { get; set; }

    /// <summary>Unique: a payment can be reversed only once.</summary>
    public Guid PaymentId { get; set; }

    /// <summary>The original payment's branch; reports count the reversal there.</summary>
    public Guid BranchId { get; set; }

    public required string Reason { get; set; }
    public DateTimeOffset ReversedAt { get; set; }
    public Payment? Payment { get; set; }
}
