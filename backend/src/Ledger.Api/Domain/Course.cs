namespace Ledger.Api.Domain;

public class Course
{
    public Guid Id { get; set; }
    public Guid ProgramId { get; set; }
    public required string Name { get; set; }

    /// <summary>Current fee in whole taka. Enrolled students keep their own snapshot.</summary>
    public long Fee { get; set; }
}
