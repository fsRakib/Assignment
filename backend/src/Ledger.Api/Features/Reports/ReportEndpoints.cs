namespace Ledger.Api.Features.Reports;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/branches/{branchId:guid}/collections", async (Guid branchId, string? date, ReportService reports, CancellationToken ct) =>
            Results.Ok(await reports.DailyCollectionAsync(branchId, date, ct)));

        // Bonus: total due of the branch's students, grouped by program.
        app.MapGet("/branches/{branchId:guid}/due-report", async (Guid branchId, ReportService reports, CancellationToken ct) =>
            Results.Ok(await reports.DueReportAsync(branchId, ct)));
    }
}
