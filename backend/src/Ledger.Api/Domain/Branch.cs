namespace Ledger.Api.Domain;

public class Branch
{
    public Guid Id { get; set; }
    public required string Name { get; set; }

    /// <summary>
    /// 1..999, allocated from a database sequence. It is the first three digits of every
    /// receipt number issued by this branch, so a receipt identifies its branch.
    /// </summary>
    public int Code { get; set; }

    /// <summary>
    /// Last receipt sequence issued by this branch. Incremented under a row lock in the same
    /// transaction that inserts the payment, so numbers are gap-free and never repeat.
    /// </summary>
    public long LastReceiptSequence { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
