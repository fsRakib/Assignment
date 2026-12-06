using System.Text.RegularExpressions;
using Ledger.Api.Common;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features.Students;

public static class StudentEndpoints
{
    public static void MapStudentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/students", Enroll);
        app.MapGet("/students", List);
        app.MapGet("/students/{studentId:guid}", Get);
    }

    private static async Task<IResult> Enroll(EnrollStudentRequest req, EnrollmentService enrollment, LedgerDbContext db, CancellationToken ct)
    {
        var student = await enrollment.EnrollAsync(req, ct);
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
