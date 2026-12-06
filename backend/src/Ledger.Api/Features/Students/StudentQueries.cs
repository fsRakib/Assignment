using System.Text.RegularExpressions;
using Ledger.Api.Common;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features.Students;

/// <summary>Read side for students: the full account view and the searchable list.</summary>
public static class StudentQueries
{
    public static async Task<StudentAccountDto> LoadAsync(LedgerDbContext db, Guid studentId, CancellationToken ct)
    {
        var s = await db.Students.AsNoTracking()
            .Include(x => x.Branch).Include(x => x.Program).Include(x => x.Courses)
            .FirstOrDefaultAsync(x => x.Id == studentId, ct)
            ?? throw ApiException.NotFound("Student not found.", ErrorCodes.StudentNotFound);

        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.StudentId == studentId)
            .OrderByDescending(p => p.ReceivedAt).ThenByDescending(p => p.ReceiptNumber)
            .Select(p => new PaymentDto(
                p.Id, p.ReceiptNumber, p.Amount, p.ReceivedAt, p.BranchId,
                db.Branches.Where(b => b.Id == p.BranchId).Select(b => b.Name).First(),
                p.Reversal == null ? null : new ReversalDto(p.Reversal.Id, p.Reversal.Reason, p.Reversal.ReversedAt)))
            .ToListAsync(ct);

        // due = payable - sum of payments that have NOT been reversed.
        var paid = payments.Where(p => p.Reversal is null).Sum(p => p.Amount);

        // Course-wise discount is a display breakdown of the student's total discount.
        var courses = s.Courses.OrderBy(c => c.CourseName).ToList();
        var discounts = FeeCalculator.AllocateDiscount(courses.Select(c => c.Fee).ToList(), s.DiscountPercent, s.TotalDiscount);

        return new StudentAccountDto(
            s.Id, s.Name, s.Mobile, s.BranchId, s.Branch!.Name, s.ProgramId, s.Program!.Name,
            s.DiscountPercent, s.TotalFee, s.TotalDiscount, s.TotalPayable,
            paid, s.TotalPayable - paid, s.CreatedAt,
            courses.Select((c, i) => new StudentCourseDto(c.CourseId, c.CourseName, c.Fee, discounts[i], c.Fee - discounts[i])).ToList(),
            payments);
    }

    /// <summary>Students with their due, optionally filtered by branch and a name/mobile search.</summary>
    public static async Task<List<StudentSummaryDto>> SearchAsync(
        LedgerDbContext db, string? search, Guid? branchId, CancellationToken ct)
    {
        var q = db.Students.AsNoTracking().AsQueryable();
        if (branchId is not null) q = q.Where(s => s.BranchId == branchId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var byName = $"%{EscapeLike(term)}%";
            // Mobiles are stored without spaces/dashes, so compare against the cleaned input too.
            var byMobile = $"%{EscapeLike(Regex.Replace(term, @"[\s\-()]", ""))}%";
            q = q.Where(s => EF.Functions.ILike(s.Name, byName) || EF.Functions.ILike(s.Mobile, byMobile));
        }

        var rows = await q.OrderBy(s => s.Name).ThenBy(s => s.CreatedAt)
            .Select(s => new
            {
                s.Id, s.Name, s.Mobile, s.BranchId, BranchName = s.Branch!.Name,
                s.ProgramId, ProgramName = s.Program!.Name, s.TotalPayable,
                Paid = s.Payments.Where(p => p.Reversal == null).Sum(p => (long?)p.Amount) ?? 0L,
            })
            .ToListAsync(ct);

        return rows.Select(r => new StudentSummaryDto(
            r.Id, r.Name, r.Mobile, r.BranchId, r.BranchName, r.ProgramId, r.ProgramName,
            r.TotalPayable, r.Paid, r.TotalPayable - r.Paid)).ToList();
    }

    /// <summary>Makes user text safe inside an ILIKE pattern (so "50%" searches for "50%", not "50 anything").</summary>
    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
