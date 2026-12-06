using Ledger.Api.Data;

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
        var account = await StudentQueries.LoadAsync(db, student.Id, ct);
        return Results.Created($"/students/{student.Id}", account);
    }

    private static async Task<IResult> List(string? search, Guid? branchId, LedgerDbContext db, CancellationToken ct) =>
        Results.Ok(await StudentQueries.SearchAsync(db, search, branchId, ct));

    private static async Task<IResult> Get(Guid studentId, LedgerDbContext db, CancellationToken ct) =>
        Results.Ok(await StudentQueries.LoadAsync(db, studentId, ct));
}
