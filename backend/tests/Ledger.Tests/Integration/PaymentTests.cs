using System.Net;
using System.Net.Http.Json;

namespace Ledger.Tests.Integration;

[Collection(ApiCollection.Name)]
public class PaymentTests(ApiFixture fx)
{
    private readonly ApiTestHelper api = new(fx.CreateClient());

    [Fact]
    public async Task Payment_reduces_due_and_returns_a_branch_prefixed_10_digit_receipt()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));

        var receipt = await api.PayOk(s.Id, branch.Id, 400);

        Assert.Equal(10, receipt.ReceiptNumber.Length);
        Assert.StartsWith(branch.Code.ToString("D3"), receipt.ReceiptNumber);
        Assert.Equal("0000001", receipt.ReceiptNumber[3..]);
        Assert.Equal(600, receipt.Due);
        Assert.Equal(600, (await api.Account(s.Id)).Due);
    }

    [Fact]
    public async Task Paying_more_than_due_returns_422_and_changes_nothing()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        await api.PayOk(s.Id, branch.Id, 900);

        var res = await api.Pay(s.Id, branch.Id, 101);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        var problem = await res.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();   // a response body can be read once
        Assert.Contains("due", problem.GetProperty("detail").GetString());
        Assert.Equal("due_exceeded", problem.GetProperty("code").GetString());
        Assert.Equal(100, (await api.Account(s.Id)).Due);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Non_positive_amount_returns_400(long amount)
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        Assert.Equal(HttpStatusCode.BadRequest, (await api.Pay(s.Id, branch.Id, amount)).StatusCode);
    }

    [Fact]
    public async Task Received_time_in_the_future_returns_422()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));

        var res = await api.Pay(s.Id, branch.Id, 100, receivedAt: "2026-12-11T00:00:00+06:00"); // clock is 2026-12-10

        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        Assert.Equal("future_received_at", await ApiTestHelper.Code(res));
    }

    [Fact]
    public async Task One_idempotency_key_cannot_take_payments_for_two_students_even_when_they_race()
    {
        var branch = await api.CreateBranch();
        var program = await api.CreateProgram(1000);
        var a = await api.Enroll(branch.Id, program);
        var b = await api.Enroll(branch.Id, program);
        var key = Guid.NewGuid().ToString();

        var results = await Task.WhenAll(api.Pay(a.Id, branch.Id, 100, key: key), api.Pay(b.Id, branch.Id, 100, key: key));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        var loser = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("idempotency_key_reused", await ApiTestHelper.Code(loser));
        // The failed attempt must not have used up a receipt number.
        var next = await api.PayOk(a.Id, branch.Id, 1);
        Assert.EndsWith("0000002", next.ReceiptNumber);
    }

    [Fact]
    public async Task Paying_a_student_with_nothing_due_is_refused_with_its_own_code()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(500));
        await api.PayOk(s.Id, branch.Id, 500);

        var res = await api.Pay(s.Id, branch.Id, 1);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        Assert.Equal("nothing_due", await ApiTestHelper.Code(res));
    }

    [Fact]
    public async Task A_student_can_pay_at_any_branch_and_the_receipt_belongs_to_that_branch()
    {
        var home = await api.CreateBranch();
        var other = await api.CreateBranch();
        var s = await api.Enroll(home.Id, await api.CreateProgram(1_000));

        var receipt = await api.PayOk(s.Id, other.Id, 100);

        Assert.StartsWith(other.Code.ToString("D3"), receipt.ReceiptNumber);
        Assert.Equal(other.Id, receipt.BranchId);
    }

    [Fact]
    public async Task Same_idempotency_key_creates_one_payment_and_returns_the_same_receipt()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        var key = Guid.NewGuid().ToString();

        var first = await api.Pay(s.Id, branch.Id, 300, key: key);
        var second = await api.Pay(s.Id, branch.Id, 300, key: key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var a = await ApiTestHelper.Ok<Ledger.Api.Features.Payments.ReceiptDto>(first, HttpStatusCode.Created);
        var b = await ApiTestHelper.Ok<Ledger.Api.Features.Payments.ReceiptDto>(second, HttpStatusCode.OK);
        Assert.Equal(a.ReceiptNumber, b.ReceiptNumber);
        Assert.Single((await api.Account(s.Id)).Payments);
    }

    [Fact]
    public async Task Concurrent_payments_never_exceed_the_due()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));

        // 30 cashiers each try to take 100 from a student who owes 1000.
        var results = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => api.Pay(s.Id, branch.Id, 100)));

        Assert.Equal(10, results.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(20, results.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
        var account = await api.Account(s.Id);
        Assert.Equal(1_000, account.TotalPaid);
        Assert.Equal(0, account.Due);
    }

    [Fact]
    public async Task Receipt_numbers_are_gap_free_and_unique_under_concurrency_even_when_some_payments_fail()
    {
        var branch = await api.CreateBranch();
        var program = await api.CreateProgram(500);
        var students = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => api.Enroll(branch.Id, program)));

        // Each student owes 500 and receives 4 attempts of 200: 2 succeed, 2 fail with 422.
        var attempts = students.SelectMany(s => Enumerable.Range(0, 4).Select(_ => api.Pay(s.Id, branch.Id, 200)));
        var results = await Task.WhenAll(attempts);

        Assert.Equal(8 * 2, results.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(8 * 2, results.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));

        var sequences = (await Task.WhenAll(students.Select(s => api.Account(s.Id))))
            .SelectMany(a => a.Payments).Select(p => long.Parse(p.ReceiptNumber[3..])).OrderBy(x => x).ToList();
        Assert.Equal(Enumerable.Range(1, 16).Select(i => (long)i), sequences);   // 1..16, no gaps, no duplicates
    }

    [Fact]
    public async Task Each_branch_has_its_own_independent_sequence()
    {
        var a = await api.CreateBranch();
        var b = await api.CreateBranch();
        var program = await api.CreateProgram(1_000);
        var s = await api.Enroll(a.Id, program);

        var r1 = await api.PayOk(s.Id, a.Id, 10);
        var r2 = await api.PayOk(s.Id, b.Id, 10);
        var r3 = await api.PayOk(s.Id, a.Id, 10);

        Assert.Equal(new[] { "0000001", "0000001", "0000002" }, new[] { r1, r2, r3 }.Select(r => r.ReceiptNumber[3..]));
    }
}
