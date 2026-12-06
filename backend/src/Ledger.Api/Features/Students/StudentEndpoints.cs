using System.Text.RegularExpressions;
using Ledger.Api.Common;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features.Students;

public static partial class StudentEndpoints
{
    public static void MapStudentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/students", Enroll);
        app.MapGet("/students", List);
        app.MapGet("/students/{studentId:guid}", Get);
    }

    [GeneratedRegex(@"^\+?\d{7,15}$")]
    private static partial Regex MobilePattern();

    private static async Task<IResult> Enroll(EnrollStudentRequest req, LedgerDbContext db, CancellationToken ct)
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
            throw ApiException.BadRequest("The selected branch does not exist.");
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
            CreatedAt = DateTimeOffset.UtcNow,
            Courses = courses.Select(c => new StudentCourse { CourseId = c.Id, CourseName = c.Name, Fee = c.Fee }).ToList(),
        };
        db.Students.Add(student);
        await db.SaveChangesAsync(ct);

        var account = await StudentAccounts.LoadAsync(db, student.Id, ct);
        return Results.Created($"/students/{student.Id}", account);
    }

    private static async Task<IResult> List(string? search, Guid? branchId, LedgerDbContext db, CancellationToken ct)
    {
        var q = db.Students.AsNoTracking().AsQueryable();
        if (branchId is not null) q = q.Where(s => s.BranchId == branchId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var pattern = $"%{term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            var digits = Regex.Replace(term, @"[\s\-()]", "");
            var mobilePattern = $"%{digits.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            q = q.Where(s => EF.Functions.ILike(s.Name, pattern) || EF.Functions.ILike(s.Mobile, mobilePattern));
        }

        var rows = await q.OrderBy(s => s.Name).ThenBy(s => s.CreatedAt)
            .Select(s => new
            {
                s.Id, s.Name, s.Mobile, s.BranchId, BranchName = s.Branch!.Name,
                s.ProgramId, ProgramName = s.Program!.Name, s.TotalPayable,
                Paid = s.Payments.Where(p => p.Reversal == null).Sum(p => (long?)p.Amount) ?? 0L,
            })
            .ToListAsync(ct);

        return Results.Ok(rows.Select(r => new StudentSummaryDto(
            r.Id, r.Name, r.Mobile, r.BranchId, r.BranchName, r.ProgramId, r.ProgramName,
            r.TotalPayable, r.Paid, r.TotalPayable - r.Paid)));
    }

    private static async Task<IResult> Get(Guid studentId, LedgerDbContext db, CancellationToken ct) =>
        Results.Ok(await StudentAccounts.LoadAsync(db, studentId, ct));
}
