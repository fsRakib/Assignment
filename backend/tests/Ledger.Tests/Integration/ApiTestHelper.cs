using System.Net;
using System.Net.Http.Json;
using Ledger.Api.Features.Payments;
using Ledger.Api.Features.Reports;
using Ledger.Api.Features.Catalog;
using Ledger.Api.Features.Students;

namespace Ledger.Tests.Integration;

/// <summary>Thin typed helper over the HTTP API used by every integration test.</summary>
public class ApiTestHelper(HttpClient http)
{
    public HttpClient Http { get; } = http;
    private static string Unique() => Guid.NewGuid().ToString("N")[..8];

    public async Task<BranchResponse> CreateBranch(string? name = null) =>
        await Ok<BranchResponse>(await Http.PostAsJsonAsync("/branches", new { name = name ?? $"Branch {Unique()}" }), HttpStatusCode.Created);

    /// <summary>Creates a program whose courses have the given fees.</summary>
    public async Task<ProgramResponse> CreateProgram(params long[] fees) =>
        await Ok<ProgramResponse>(await Http.PostAsJsonAsync("/programs", new
        {
            name = $"Program {Unique()}",
            courses = fees.Select((f, i) => new { name = $"Course {i + 1}", fee = f }).ToArray(),
        }), HttpStatusCode.Created);

    public async Task<StudentAccountDto> Enroll(Guid branchId, ProgramResponse program, decimal discount = 0, int? courseCount = null)
    {
        var ids = program.Courses.Take(courseCount ?? program.Courses.Count).Select(c => c.Id).ToArray();
        return await Ok<StudentAccountDto>(await Http.PostAsJsonAsync("/students", new
        {
            name = $"Student {Unique()}", mobile = "017" + Random.Shared.Next(10000000, 99999999),
            branchId, programId = program.Id, courseIds = ids, discountPercent = discount,
        }), HttpStatusCode.Created);
    }

    public Task<HttpResponseMessage> Pay(Guid studentId, Guid branchId, long amount, string? receivedAt = null, string? key = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"/students/{studentId}/payments")
        {
            Content = JsonContent.Create(new { amount, branchId, receivedAt }),
        };
        if (key is not null) req.Headers.Add("Idempotency-Key", key);
        return Http.SendAsync(req);
    }

    public async Task<ReceiptDto> PayOk(Guid studentId, Guid branchId, long amount, string? receivedAt = null) =>
        await Ok<ReceiptDto>(await Pay(studentId, branchId, amount, receivedAt), HttpStatusCode.Created);

    public Task<HttpResponseMessage> Reverse(Guid paymentId, string reason = "entered by mistake") =>
        Http.PostAsJsonAsync($"/payments/{paymentId}/reversal", new { reason });

    public Task<StudentAccountDto> Account(Guid studentId) =>
        Http.GetFromJsonAsync<StudentAccountDto>($"/students/{studentId}")!;

    public Task<DailyCollectionDto> Collections(Guid branchId, string date) =>
        Http.GetFromJsonAsync<DailyCollectionDto>($"/branches/{branchId}/collections?date={date}")!;

    public static async Task<T> Ok<T>(HttpResponseMessage r, HttpStatusCode expected)
    {
        Assert.True(r.StatusCode == expected, $"Expected {(int)expected} but got {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>())!;
    }

    /// <summary>The stable machine-readable error code of a problem response.</summary>
    public static async Task<string> Code(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("code").GetString()!;

    public static async Task<string> Detail(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("detail").GetString()!;
}
