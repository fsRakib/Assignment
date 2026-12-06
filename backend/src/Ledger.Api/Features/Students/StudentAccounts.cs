using Ledger.Api.Common;
using Ledger.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features.Students;

/// <summary>Builds the student account view. Shared by enrollment, details and payments.</summary>
public static class StudentAccounts
{
    public static async Task<StudentAccountDto> LoadAsync(LedgerDbContext db, Guid studentId, CancellationToken ct)
    {
        var s = await db.Students.AsNoTracking()
            .Include(x => x.Branch).Include(x => x.Program).Include(x => x.Courses)
            .FirstOrDefaultAsync(x => x.Id == studentId, ct)
            ?? throw ApiException.NotFound("Student not found.");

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

        return new StudentAccountDto(
            s.Id, s.Name, s.Mobile, s.BranchId, s.Branch!.Name, s.ProgramId, s.Program!.Name,
            s.DiscountPercent, s.TotalFee, s.TotalDiscount, s.TotalPayable,
            paid, s.TotalPayable - paid, s.CreatedAt,
            s.Courses.OrderBy(c => c.CourseName).Select(c => new StudentCourseDto(c.CourseId, c.CourseName, c.Fee)).ToList(),
            payments);
    }
}
