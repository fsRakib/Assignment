using System.Net;

namespace Ledger.Tests.Integration;

[Collection(ApiCollection.Name)]
public class ReversalTests(ApiFixture fx)
{
    private readonly ApiTestHelper api = new(fx.CreateClient());

    [Fact]
    public async Task Reversal_restores_the_due_and_keeps_the_payment_visible()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        var p = await api.PayOk(s.Id, branch.Id, 700);

        var res = await api.Reverse(p.Id, "wrong student");
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        var account = await api.Account(s.Id);
        Assert.Equal(1_000, account.Due);
        Assert.Equal(0, account.TotalPaid);
        var shown = Assert.Single(account.Payments);
        Assert.Equal("wrong student", shown.Reversal!.Reason);
    }

    [Fact]
    public async Task Reversing_twice_returns_409()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        var p = await api.PayOk(s.Id, branch.Id, 100);

        await api.Reverse(p.Id);
        var again = await api.Reverse(p.Id);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("already_reversed", await ApiTestHelper.Code(again));
    }

    [Fact]
    public async Task Concurrent_reversals_of_one_payment_succeed_exactly_once()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        var p = await api.PayOk(s.Id, branch.Id, 100);

        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => api.Reverse(p.Id)));

        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(11, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Reason_is_required()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        var p = await api.PayOk(s.Id, branch.Id, 100);

        Assert.Equal(HttpStatusCode.BadRequest, (await api.Reverse(p.Id, "  ")).StatusCode);
    }

    [Fact]
    public async Task Unknown_payment_returns_404()
    {
        var res = await api.Reverse(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("payment_not_found", await ApiTestHelper.Code(res));
    }

    [Fact]
    public async Task A_reversed_receipt_number_is_never_reissued()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        var first = await api.PayOk(s.Id, branch.Id, 100);
        await api.Reverse(first.Id);

        var next = await api.PayOk(s.Id, branch.Id, 100);

        Assert.NotEqual(first.ReceiptNumber, next.ReceiptNumber);
        Assert.Equal("0000002", next.ReceiptNumber[3..]);
    }

    [Fact]
    public async Task Reversed_amount_can_be_collected_again_but_not_more()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        var p = await api.PayOk(s.Id, branch.Id, 1_000);
        await api.Reverse(p.Id);

        await api.PayOk(s.Id, branch.Id, 1_000);
        var extra = await api.Pay(s.Id, branch.Id, 1);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, extra.StatusCode);
    }

    [Fact]
    public async Task Concurrent_payment_and_reversal_on_one_student_keep_due_consistent()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(1_000));
        var p = await api.PayOk(s.Id, branch.Id, 1_000);

        // Reverse the full payment while 5 cashiers race to collect the freed 1000.
        var tasks = new List<Task<HttpResponseMessage>> { api.Reverse(p.Id) };
        tasks.AddRange(Enumerable.Range(0, 5).Select(_ => api.Pay(s.Id, branch.Id, 1_000)));
        await Task.WhenAll(tasks);

        var account = await api.Account(s.Id);
        Assert.InRange(account.TotalPaid, 0, 1_000);          // never over-collected
        Assert.Equal(1_000 - account.TotalPaid, account.Due);
    }
}
