namespace Ledger.Api.Domain;

public class TrainingProgram
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<Course> Courses { get; set; } = [];
}
