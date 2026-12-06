namespace Ledger.Api.Domain;

/// <summary>Immutable once written. Mistakes are corrected with a <see cref="PaymentReversal"/>.</summary>
public class Payment
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }

    /// <summary>The branch counter where the money was taken (the cashier's branch).</summary>
    public Guid BranchId { get; set; }

    public long Amount { get; set; }

    /// <summary>10 digits: 3-digit branch code + 7-digit branch sequence.</summary>
    public required string ReceiptNumber { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Client-supplied key making retries / double-clicks safe.</summary>
    public string? IdempotencyKey { get; set; }

    public Student? Student { get; set; }
    public PaymentReversal? Reversal { get; set; }
}
