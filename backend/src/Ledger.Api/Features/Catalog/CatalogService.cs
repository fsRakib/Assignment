using Ledger.Api.Common;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ledger.Api.Features.Catalog;

/// <summary>Branches, programs and course fees. Owns validation, persistence and cache invalidation.</summary>
public class CatalogService(LedgerDbContext db, IReadCache cache, TimeProvider clock)
{
    public async Task<BranchResponse> CreateBranchAsync(CreateBranchRequest req, CancellationToken ct)
    {
        var v = new Validator();
        var name = v.RequireText(req.Name, "Branch name", 120);
        v.ThrowIfInvalid();

        if (await db.Branches.AnyAsync(b => b.Name == name, ct)) throw DuplicateBranch(name);

        var branch = new Branch { Id = Guid.NewGuid(), Name = name, CreatedAt = clock.GetUtcNow() };
        db.Branches.Add(branch);
        try
        {
            await db.SaveChangesAsync(ct);   // the database assigns the 3-digit receipt prefix from a sequence
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "2200H" })
        {
            // sequence_generator_limit_exceeded: all 999 three-digit branch codes are used.
            throw ApiException.Unprocessable("The maximum of 999 branches has been reached.", ErrorCodes.BranchLimitReached);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw DuplicateBranch(name);   // lost a race with another instance creating the same name
        }

        await cache.InvalidateAsync(CacheKeys.Branches);
        return new BranchResponse(branch.Id, branch.Name, branch.Code);
    }

    public Task<List<BranchResponse>> ListBranchesAsync(CancellationToken ct) =>
        cache.GetOrCreateAsync(CacheKeys.Branches, () => db.Branches.AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new BranchResponse(b.Id, b.Name, b.Code))
            .ToListAsync(ct), CacheKeys.Ttl);

    public async Task<ProgramResponse> CreateProgramAsync(CreateProgramRequest req, CancellationToken ct)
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
            throw ApiException.Conflict($"A program named \"{name}\" already exists.", ErrorCodes.DuplicateName);

        var program = new TrainingProgram { Id = Guid.NewGuid(), Name = name, CreatedAt = clock.GetUtcNow(), Courses = courses };
        db.Programs.Add(program);
        await db.SaveChangesAsync(ct);
        await cache.InvalidateAsync(CacheKeys.Programs);
        return ToResponse(program);
    }

    public Task<List<ProgramResponse>> ListProgramsAsync(CancellationToken ct) =>
        cache.GetOrCreateAsync(CacheKeys.Programs, async () =>
        {
            var programs = await db.Programs.AsNoTracking().Include(p => p.Courses).OrderBy(p => p.Name).ToListAsync(ct);
            return programs.Select(ToResponse).ToList();
        }, CacheKeys.Ttl);

    public async Task<CourseResponse> UpdateCourseFeeAsync(Guid courseId, UpdateCourseFeeRequest req, CancellationToken ct)
    {
        new Validator().Check(req.Fee is >= 0, "Fee must be a whole number of taka, 0 or more.").ThrowIfInvalid();

        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct)
            ?? throw ApiException.NotFound("Course not found.", ErrorCodes.CourseNotFound);

        // Only the course's current fee changes. Enrolled students hold their own snapshot.
        course.Fee = req.Fee!.Value;
        await db.SaveChangesAsync(ct);
        await cache.InvalidateAsync(CacheKeys.Programs);
        return new CourseResponse(course.Id, course.Name, course.Fee);
    }

    private static ApiException DuplicateBranch(string name) =>
        ApiException.Conflict($"A branch named \"{name}\" already exists.", ErrorCodes.DuplicateName);

    private static ProgramResponse ToResponse(TrainingProgram p) => new(
        p.Id, p.Name, p.Courses.OrderBy(c => c.Name).Select(c => new CourseResponse(c.Id, c.Name, c.Fee)).ToList());
}
