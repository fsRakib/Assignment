namespace Ledger.Api.Domain;

/// <summary>A course the student enrolled in, with the fee as it was at enrollment time.</summary>
public class StudentCourse
{
    public Guid StudentId { get; set; }
    public Guid CourseId { get; set; }
    public required string CourseName { get; set; }
    public long Fee { get; set; }
    public Course? Course { get; set; }
}
