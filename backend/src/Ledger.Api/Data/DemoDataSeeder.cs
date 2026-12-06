using Ledger.Api.Common;
using Ledger.Api.Domain;
using Ledger.Api.Features.Payments;
using Ledger.Api.Features.Students;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Data;

/// <summary>
/// Loads realistic demo data into an EMPTY database so a reviewer can see every UI state straight away.
/// It goes through the same services as the API (enrollment rules, payment locking, receipts, reversals),
/// so the data is exactly what real use would produce. Dates are relative to "today" in Bangladesh, so it
/// looks right whenever the app is started. Never touches a database that already has branches.
/// </summary>
public class DemoDataSeeder(
    LedgerDbContext db, EnrollmentService enrollment, PaymentService payments, TimeProvider clock, ILogger<DemoDataSeeder> logger)
{
    private const long SeedLockKey = 727_274_002;
    private readonly DateOnly _today = DateOnly.FromDateTime((clock.GetUtcNow() + DhakaTime.Offset).DateTime);

    public static async Task SeedIfEmptyAsync(IServiceProvider services, CancellationToken ct = default)
    {
        // The lock stops several instances starting at once from each seeding.
        using var lockScope = services.CreateScope();
        var lockDb = lockScope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        await lockDb.Database.OpenConnectionAsync(ct);
        try
        {
            await lockDb.Database.ExecuteSqlRawAsync("SELECT pg_advisory_lock({0})", [SeedLockKey], ct);
            try
            {
                using var scope = services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync(ct);
            }
            finally { await lockDb.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock({0})", [SeedLockKey], ct); }
        }
        finally { await lockDb.Database.CloseConnectionAsync(); }
    }

    public async Task SeedAsync(CancellationToken ct)
    {
        if (await db.Branches.AnyAsync(ct)) return;
        logger.LogInformation("Empty database: loading demo data (disable with Seed__DemoData=false)");

        // ---- setup -------------------------------------------------------------------------
        var dhaka = await AddBranch("Dhaka Main", ct);
        var ctg = await AddBranch("Chattogram", ct);
        var rajshahi = await AddBranch("Rajshahi", ct);
        await AddBranch("Sylhet Sadar", ct);                       // no students: shows the empty states

        var web = await AddProgram("Web Development - Spring 2027 Batch",
            [("Frontend", 10000), ("Backend", 15000), ("Database", 8000)], ct);
        var da = await AddProgram("Data Analytics - Spring 2027 Batch", [("Python", 9000), ("SQL", 7000)], ct);
        var big = await AddProgram("Full-Stack Engineering Bootcamp with Cloud, DevOps and Interview Preparation - Winter 2027",
            [("HTML & CSS", 4000), ("JavaScript", 6000), ("React", 9000), ("Node.js & APIs", 9500),
             ("PostgreSQL", 7000), ("Docker & CI/CD", 8000), ("System Design", 12000)], ct);
        var free = await AddProgram("Community Workshop (free seats)", [("Intro to Computers", 0)], ct);

        // ---- named cases, one per interesting UI state --------------------------------------
        var rahim = await Enroll("Rahim Uddin", "01711000111", dhaka, web, 3, 15, ct);              // partial; one payment at another branch
        await Pay(rahim, dhaka, 10000, Ago(4, 10, 0), ct);
        await Pay(rahim, dhaka, 5000, Ago(3, 11, 30), ct);
        await Pay(rahim, ctg, 3000, Ago(2, 14, 0), ct);

        var nusrat = await Enroll("Nusrat Jahan", "01819222333", dhaka, web, 2, 0, ct);             // paid in full in one go
        await Pay(nusrat, dhaka, nusrat.TotalPayable, Ago(2, 10, 20), ct);

        await Enroll("Mim Chowdhury (100% scholarship)", "01544100100", dhaka, web, 2, 100, ct);    // payable 0, never paid
        await Enroll("Imran Khan (33.33% discount)", "01366333333", ctg, da, 2, 33.33m, ct);        // fractional percent
        await Enroll("Abdullah Al Mamun Mohammad Rafiqul Islam Chowdhury", "01911555666", dhaka, big, 7, 20, ct); // long name, 7 courses
        await Enroll("Workshop Guest", "01800000001", rajshahi, free, 1, 0, ct);                    // fee 0
        await Enroll("Tahmid Islam", "01422334455", dhaka, web, 1, 0, ct);                          // unpaid

        var shirin = await Enroll("Shirin Sultana", "01712121212", dhaka, web, 3, 0, ct);           // paid off in installments, two branches
        await Pay(shirin, dhaka, 10000, Ago(4, 10, 15), ct);
        await Pay(shirin, ctg, 8000, Ago(3, 15, 40), ct);
        await Pay(shirin, dhaka, 15000, Ago(2, 11, 5), ct);

        var jahid = await Enroll("Jahid Hasan", "01655777888", ctg, web, 2, 5, ct);                 // old payment reversed TODAY, then paid again
        var jahid1 = await Pay(jahid, ctg, 5000, Ago(3, 12, 0), ct);
        await Pay(jahid, ctg, 7000, Ago(2, 16, 20), ct);
        await Reverse(jahid1, "Cheque bounced", ct);
        await Pay(jahid, ctg, 5000, Ago(1, 10, 0), ct);

        var sumaiya = await Enroll("Sumaiya Rahman", "01577999000", dhaka, da, 2, 0, ct);          // two reversals, still owes
        var s1 = await Pay(sumaiya, dhaka, 3000, Ago(2, 9, 30), ct);
        var s2 = await Pay(sumaiya, dhaka, 4000, Ago(2, 14, 10), ct);
        await Pay(sumaiya, dhaka, 2500, Ago(1, 13, 0), ct);
        await Reverse(s1, "Duplicate entry", ct);
        await Reverse(s2, "Wrong student - belongs to Rahim", ct);

        var nabila = await Enroll("Nabila Karim", "01733445566", dhaka, da, 1, 0, ct);             // paid at another branch's counter
        await Pay(nabila, rajshahi, 4000, Ago(1, 17, 45), ct);

        // ---- bulk, deterministic, for scrolling and search ------------------------------------
        uint seed = 7;
        double Rnd() { seed = unchecked(seed * 1664525u + 1013904223u); return seed / 4294967296.0; }
        T Pick<T>(IReadOnlyList<T> items) => items[(int)(Rnd() * items.Count)];
        string[] first = ["Rahim", "Karim", "Salma", "Mehedi", "Tania", "Rafi", "Lamia", "Sohel", "Anika", "Fahim", "Ishrat", "Nayeem", "Jannat", "Shakib", "Maliha"];
        string[] last = ["Uddin", "Ahmed", "Begum", "Hasan", "Akter", "Sarker", "Mia", "Khatun", "Rahman", "Das"];
        decimal[] discounts = [0, 0, 5, 10, 15, 12.5m];
        Branch[] branches = [dhaka, ctg, rajshahi];
        TrainingProgram[] programs = [web, da, big];

        for (var i = 0; i < 30; i++)
        {
            var branch = Pick(branches);
            var program = Pick(programs);
            var s = await Enroll($"{Pick(first)} {Pick(last)}", $"017{10000000 + (int)(Rnd() * 89999999)}", branch, program,
                1 + (int)(Rnd() * program.Courses.Count), Pick(discounts), ct);
            var r = Rnd();
            if (r < 0.25 || s.TotalPayable == 0) continue;                               // leave some unpaid
            var amount = r < 0.55 ? s.TotalPayable : Math.Max(1, s.TotalPayable * (2 + (int)(Rnd() * 7)) / 10);
            var daysAgo = Pick(new[] { 3, 2, 1, 0 });                                    // 0 = received just now
            await Pay(s, branch, amount, Ago(daysAgo, 9 + (int)(Rnd() * 9), Pick(new[] { 5, 20, 45 })), ct);
        }

        logger.LogInformation("Demo data loaded: {Students} students", await db.Students.CountAsync(ct));
    }

    /// <summary>A Bangladesh-time timestamp <paramref name="daysAgo"/> days back; null (= now) for today so it is never in the future.</summary>
    private string? Ago(int daysAgo, int hour, int minute) =>
        daysAgo == 0 ? null : $"{_today.AddDays(-daysAgo):yyyy-MM-dd}T{hour:D2}:{minute:D2}:00";

    private async Task<Branch> AddBranch(string name, CancellationToken ct)
    {
        var branch = new Branch { Id = Guid.NewGuid(), Name = name, CreatedAt = clock.GetUtcNow() };
        db.Branches.Add(branch);
        await db.SaveChangesAsync(ct);
        return branch;
    }

    private async Task<TrainingProgram> AddProgram(string name, (string Name, long Fee)[] courses, CancellationToken ct)
    {
        var program = new TrainingProgram
        {
            Id = Guid.NewGuid(), Name = name, CreatedAt = clock.GetUtcNow(),
            Courses = courses.OrderBy(c => c.Name).Select(c => new Course { Id = Guid.NewGuid(), Name = c.Name, Fee = c.Fee }).ToList(),
        };
        db.Programs.Add(program);
        await db.SaveChangesAsync(ct);
        return program;
    }

    private Task<Student> Enroll(string name, string mobile, Branch branch, TrainingProgram program, int courseCount, decimal percent, CancellationToken ct) =>
        enrollment.EnrollAsync(new EnrollStudentRequest(name, mobile, branch.Id, program.Id,
            program.Courses.Take(courseCount).Select(c => c.Id).ToList(), percent), ct);

    private async Task<ReceiptDto> Pay(Student student, Branch branch, long amount, string? receivedAt, CancellationToken ct) =>
        (await payments.TakePaymentAsync(student.Id, new TakePaymentRequest(amount, branch.Id, receivedAt), null, ct)).Receipt;

    private Task<ReversalResultDto> Reverse(ReceiptDto receipt, string reason, CancellationToken ct) =>
        payments.ReverseAsync(receipt.Id, new ReverseRequest(reason), ct);
}
