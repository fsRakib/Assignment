namespace Ledger.Api.Domain;

public class Student
{
    public Guid Id { get; set; }
    public Guid BranchId { get; set; }
    public Guid ProgramId { get; set; }
    public required string Name { get; set; }
    public required string Mobile { get; set; }

    /// <summary>0..100 with at most two decimal places.</summary>
    public decimal DiscountPercent { get; set; }

    // Snapshot taken at enrollment (whole taka). Later fee changes never touch these.
    public long TotalFee { get; set; }
    public long TotalDiscount { get; set; }
    public long TotalPayable { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Branch? Branch { get; set; }
    public TrainingProgram? Program { get; set; }
    public List<StudentCourse> Courses { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
}
