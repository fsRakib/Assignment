using System.Text.RegularExpressions;
using Ledger.Api.Common;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features.Students;

/// <summary>Validates and enrolls a student, snapshotting the fees. Used by the API and the demo-data seeder.</summary>
public partial class EnrollmentService(LedgerDbContext db, TimeProvider clock)
{
    [GeneratedRegex(@"^\+?\d{7,15}$")]
    private static partial Regex MobilePattern();

    public async Task<Student> EnrollAsync(EnrollStudentRequest req, CancellationToken ct)
    {
        var v = new Validator();
        var name = v.RequireText(req.Name, "Student name", 160);
        // Spaces and dashes are typed freely; store a clean number so search and uniqueness work.
        var mobile = Regex.Replace(req.Mobile ?? "", @"[\s\-()]", "");
        v.Check(MobilePattern().IsMatch(mobile), "Mobile number must be 7 to 15 digits (an optional leading +).");
        v.Check(req.BranchId is not null, "Branch is required.");
        v.Check(req.ProgramId is not null, "Program is required.");
        var courseIds = (req.CourseIds ?? []).Distinct().ToList();
        v.Check(courseIds.Count > 0, "Select at least one course.");
        var percent = req.DiscountPercent ?? 0m;
        v.Check(FeeCalculator.IsValidPercent(percent), "Discount must be between 0 and 100 with at most 2 decimal places.");
        v.ThrowIfInvalid();

        if (!await db.Branches.AnyAsync(b => b.Id == req.BranchId, ct))
            throw ApiException.BadRequest("The selected branch does not exist.", ErrorCodes.BranchNotFound);
        if (!await db.Programs.AnyAsync(p => p.Id == req.ProgramId, ct))
            throw ApiException.BadRequest("The selected program does not exist.");

        var courses = await db.Courses.AsNoTracking()
            .Where(c => c.ProgramId == req.ProgramId && courseIds.Contains(c.Id)).ToListAsync(ct);
        if (courses.Count != courseIds.Count)
            throw ApiException.BadRequest("Some selected courses do not belong to the selected program.");

        // Snapshot: from here on, later fee changes never affect this student.
        var totalFee = courses.Sum(c => c.Fee);
        var totalDiscount = FeeCalculator.Discount(totalFee, percent);

        var student = new Student
        {
            Id = Guid.NewGuid(), Name = name, Mobile = mobile,
            BranchId = req.BranchId!.Value, ProgramId = req.ProgramId!.Value,
            DiscountPercent = percent,
            TotalFee = totalFee, TotalDiscount = totalDiscount, TotalPayable = totalFee - totalDiscount,
            CreatedAt = clock.GetUtcNow(),
            Courses = courses.Select(c => new StudentCourse { CourseId = c.Id, CourseName = c.Name, Fee = c.Fee }).ToList(),
        };
        db.Students.Add(student);
        await db.SaveChangesAsync(ct);
        return student;
    }
}
