using System.Globalization;
using Ledger.Api.Common;
using Ledger.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features.Reports;

/// <summary>Read-only reports. No locks and no writes, so reporting never slows down payments.</summary>
public class ReportService(LedgerDbContext db)
{
    /// <summary>
    /// Bonus. Students are attributed to the branch they enrolled at (not where they happened to pay),
    /// due = payable - non-reversed payments, grouped by program. Programs with no students are omitted.
    /// </summary>
    public async Task<BranchDueReportDto> DueReportAsync(Guid branchId, CancellationToken ct)
    {
        var branchName = await db.Branches.AsNoTracking().Where(b => b.Id == branchId)
            .Select(b => b.Name).FirstOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("Branch not found.", ErrorCodes.BranchNotFound);

        var students = await db.Students.AsNoTracking().Where(s => s.BranchId == branchId)
            .Select(s => new
            {
                s.ProgramId, ProgramName = s.Program!.Name, s.TotalPayable,
                Paid = s.Payments.Where(p => p.Reversal == null).Sum(p => (long?)p.Amount) ?? 0L,
            })
            .ToListAsync(ct);

        var programs = students.GroupBy(s => (s.ProgramId, s.ProgramName))
            .Select(g => new ProgramDueDto(g.Key.ProgramId, g.Key.ProgramName, g.Count(),
                g.Sum(x => x.TotalPayable), g.Sum(x => x.Paid), g.Sum(x => x.TotalPayable - x.Paid)))
            .OrderBy(p => p.ProgramName).ToList();

        return new BranchDueReportDto(branchId, branchName, students.Count, programs.Sum(p => p.TotalDue), programs);
    }

    public async Task<DailyCollectionDto> DailyCollectionAsync(Guid branchId, string? date, CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            throw ApiException.BadRequest("Date is required in YYYY-MM-DD format.");

        var branchName = await db.Branches.AsNoTracking().Where(b => b.Id == branchId)
            .Select(b => b.Name).FirstOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("Branch not found.", ErrorCodes.BranchNotFound);

        // The Bangladesh day, expressed as a UTC range - independent of the server's timezone.
        var (start, end) = DhakaTime.DayRange(day);

        // Payments count on the day they were received (even if reversed later: past reports never change).
        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.BranchId == branchId && p.ReceivedAt >= start && p.ReceivedAt < end)
            .OrderBy(p => p.ReceivedAt).ThenBy(p => p.ReceiptNumber)
            .Select(p => new CollectionPaymentDto(p.Id, p.ReceiptNumber, p.StudentId, p.Student!.Name, p.Amount, p.ReceivedAt))
            .ToListAsync(ct);

        // Reversals count on the day they were made, in the original payment's branch.
        var reversals = await db.PaymentReversals.AsNoTracking()
            .Where(r => r.BranchId == branchId && r.ReversedAt >= start && r.ReversedAt < end)
            .OrderBy(r => r.ReversedAt)
            .Select(r => new CollectionReversalDto(
                r.Id, r.PaymentId, r.Payment!.ReceiptNumber, r.Payment.StudentId, r.Payment.Student!.Name,
                r.Payment.Amount, r.Reason, r.ReversedAt))
            .ToListAsync(ct);

        var paymentsTotal = payments.Sum(p => p.Amount);
        var reversalsTotal = reversals.Sum(r => r.Amount);

        return new DailyCollectionDto(
            branchId, branchName, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            payments.Count, paymentsTotal, reversals.Count, reversalsTotal, paymentsTotal - reversalsTotal,
            payments, reversals);
    }
}
