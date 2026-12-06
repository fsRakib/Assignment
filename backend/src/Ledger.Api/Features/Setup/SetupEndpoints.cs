using Ledger.Api.Common;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ledger.Api.Features.Setup;

public static class SetupEndpoints
{
    public static void MapSetupEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/branches", CreateBranch);
        app.MapGet("/branches", ListBranches);
        app.MapPost("/programs", CreateProgram);
        app.MapGet("/programs", ListPrograms);
        app.MapPatch("/courses/{courseId:guid}", UpdateCourseFee);
    }

    private static async Task<IResult> CreateBranch(CreateBranchRequest req, LedgerDbContext db, IReadCache cache, CancellationToken ct)
    {
        var v = new Validator();
        var name = v.RequireText(req.Name, "Branch name", 120);
        v.ThrowIfInvalid();

        if (await db.Branches.AnyAsync(b => b.Name == name, ct))
            throw ApiException.Conflict($"A branch named \"{name}\" already exists.");

        var branch = new Branch { Id = Guid.NewGuid(), Name = name, CreatedAt = DateTimeOffset.UtcNow };
        db.Branches.Add(branch);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "2200H" })
        {
            // sequence_generator_limit_exceeded: all 999 three-digit branch codes are used.
            throw ApiException.Unprocessable("The maximum of 999 branches has been reached.");
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw ApiException.Conflict($"A branch named \"{name}\" already exists.");
        }

        await cache.InvalidateAsync(CacheKeys.Branches);
        return Results.Created($"/branches/{branch.Id}", new BranchResponse(branch.Id, branch.Name, branch.Code));
    }

    private static async Task<IResult> ListBranches(LedgerDbContext db, IReadCache cache, CancellationToken ct) =>
        Results.Ok(await cache.GetOrCreateAsync(CacheKeys.Branches, () => db.Branches.AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new BranchResponse(b.Id, b.Name, b.Code))
            .ToListAsync(ct), CacheKeys.Ttl));

    private static async Task<IResult> CreateProgram(CreateProgramRequest req, LedgerDbContext db, IReadCache cache, CancellationToken ct)
    {
        var v = new Validator();
        var name = v.RequireText(req.Name, "Program name", 160);
        v.Check(req.Courses is { Count: > 0 }, "A program needs at least one course.");

        var courses = new List<Course>();
        foreach (var (c, i) in (req.Courses ?? []).Select((c, i) => (c, i + 1)))
        {
            var courseName = v.RequireText(c.Name, $"Course {i} name", 160);
            v.Check(c.Fee is >= 0, $"Course {i} needs a fee of 0 or more (whole taka).");
            courses.Add(new Course { Id = Guid.NewGuid(), Name = courseName, Fee = c.Fee ?? 0 });
        }
        v.Check(courses.Select(c => c.Name.ToLowerInvariant()).Distinct().Count() == courses.Count,
            "Course names must be different within a program.");
        v.ThrowIfInvalid();

        if (await db.Programs.AnyAsync(p => p.Name == name, ct))
            throw ApiException.Conflict($"A program named \"{name}\" already exists.");

        var program = new TrainingProgram
        {
            Id = Guid.NewGuid(), Name = name, CreatedAt = DateTimeOffset.UtcNow, Courses = courses,
        };
        db.Programs.Add(program);
        await db.SaveChangesAsync(ct);
        await cache.InvalidateAsync(CacheKeys.Programs);

        return Results.Created($"/programs/{program.Id}", ToResponse(program));
    }

    private static async Task<IResult> ListPrograms(LedgerDbContext db, IReadCache cache, CancellationToken ct) =>
        Results.Ok(await cache.GetOrCreateAsync(CacheKeys.Programs, async () =>
        {
            var programs = await db.Programs.AsNoTracking().Include(p => p.Courses)
                .OrderBy(p => p.Name).ToListAsync(ct);
            return programs.Select(ToResponse).ToList();
        }, CacheKeys.Ttl));

    private static async Task<IResult> UpdateCourseFee(Guid courseId, UpdateCourseFeeRequest req, LedgerDbContext db, IReadCache cache, CancellationToken ct)
    {
        new Validator().Check(req.Fee is >= 0, "Fee must be a whole number of taka, 0 or more.").ThrowIfInvalid();

        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct)
            ?? throw ApiException.NotFound("Course not found.");

        // Only the course's current fee changes. Enrolled students hold their own snapshot.
        course.Fee = req.Fee!.Value;
        await db.SaveChangesAsync(ct);
        await cache.InvalidateAsync(CacheKeys.Programs);
        return Results.Ok(new CourseResponse(course.Id, course.Name, course.Fee));
    }

    private static ProgramResponse ToResponse(TrainingProgram p) => new(
        p.Id, p.Name,
        p.Courses.OrderBy(c => c.Name).Select(c => new CourseResponse(c.Id, c.Name, c.Fee)).ToList());
}
