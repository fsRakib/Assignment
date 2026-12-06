using System.Net;
using System.Net.Http.Json;

namespace Ledger.Tests.Integration;

[Collection(ApiCollection.Name)]
public class DailyCollectionTests(ApiFixture fx)
{
    private readonly ApiTestHelper api = new(fx.CreateClient());

    [Fact]
    public async Task Payments_are_counted_on_their_Bangladesh_day()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(10_000));

        // 23:59:59 Dhaka on the 1st vs 00:00:00 Dhaka on the 2nd (these are 18:00 UTC on the 1st / 2nd-minus-6h).
        await api.PayOk(s.Id, branch.Id, 100, "2026-12-01T23:59:59+06:00");
        await api.PayOk(s.Id, branch.Id, 200, "2026-12-02T00:00:00+06:00");
        // The same wall-clock moment written in UTC: 2026-12-01T18:30Z is 00:30 on the 2nd in DhakaTime.
        await api.PayOk(s.Id, branch.Id, 400, "2026-12-01T18:30:00Z");

        var first = await api.Collections(branch.Id, "2026-12-01");
        var second = await api.Collections(branch.Id, "2026-12-02");

        Assert.Equal(100, first.PaymentsTotal);
        Assert.Equal(1, first.PaymentCount);
        Assert.Equal(600, second.PaymentsTotal);
        Assert.Equal(2, second.PaymentCount);
    }

    [Fact]
    public async Task A_time_without_an_offset_is_read_as_Bangladesh_time()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(10_000));

        await api.PayOk(s.Id, branch.Id, 100, "2026-12-03T00:30:00");   // no offset

        Assert.Equal(100, (await api.Collections(branch.Id, "2026-12-03")).PaymentsTotal);
        Assert.Equal(0, (await api.Collections(branch.Id, "2026-12-02")).PaymentsTotal);
    }

    [Fact]
    public async Task Reversal_is_counted_on_the_day_it_was_made_and_never_changes_the_payment_day()
    {
        var branch = await api.CreateBranch();
        var s = await api.Enroll(branch.Id, await api.CreateProgram(10_000));
        // Received on the 5th; reversed "today" (the fixture clock is 2026-12-10 12:00 Dhaka).
        var p = await api.PayOk(s.Id, branch.Id, 500, "2026-12-05T12:00:00+06:00");
        var before = await api.Collections(branch.Id, "2026-12-05");

        await api.Reverse(p.Id, "duplicate");

        var paymentDay = await api.Collections(branch.Id, "2026-12-05");
        var reversalDay = await api.Collections(branch.Id, "2026-12-10");

        Assert.Equal(before, paymentDay with { }, new ReportComparer());   // a later reversal never rewrites history
        Assert.Equal(500, paymentDay.PaymentsTotal);
        Assert.Equal(0, paymentDay.ReversalsTotal);
        Assert.Equal(500, paymentDay.NetCollection);

        Assert.Equal(0, reversalDay.PaymentsTotal);
        Assert.Equal(500, reversalDay.ReversalsTotal);
        Assert.Equal(-500, reversalDay.NetCollection);
        Assert.Equal("duplicate", Assert.Single(reversalDay.Reversals).Reason);
    }

    private sealed class ReportComparer : IEqualityComparer<Ledger.Api.Features.Reports.DailyCollectionDto>
    {
        public bool Equals(Ledger.Api.Features.Reports.DailyCollectionDto? x, Ledger.Api.Features.Reports.DailyCollectionDto? y) =>
            x is not null && y is not null &&
            (x.PaymentCount, x.PaymentsTotal, x.ReversalCount, x.ReversalsTotal, x.NetCollection) ==
            (y.PaymentCount, y.PaymentsTotal, y.ReversalCount, y.ReversalsTotal, y.NetCollection);
        public int GetHashCode(Ledger.Api.Features.Reports.DailyCollectionDto o) => o.NetCollection.GetHashCode();
    }

    [Fact]
    public async Task Reversal_is_counted_in_the_branch_of_the_original_payment()
    {
        var a = await api.CreateBranch();
        var b = await api.CreateBranch();
        var s = await api.Enroll(a.Id, await api.CreateProgram(10_000));
        var p = await api.PayOk(s.Id, a.Id, 300, "2026-12-09T10:00:00+06:00");

        await api.Reverse(p.Id);   // "today" is 2026-12-10 (Dhaka)

        Assert.Equal(300, (await api.Collections(a.Id, "2026-12-10")).ReversalsTotal);
        Assert.Equal(0, (await api.Collections(b.Id, "2026-12-10")).ReversalsTotal);
    }

    [Fact]
    public async Task Bad_date_returns_400_and_unknown_branch_404()
    {
        var branch = await api.CreateBranch();
        Assert.Equal(HttpStatusCode.BadRequest, (await api.Http.GetAsync($"/branches/{branch.Id}/collections?date=nope")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Http.GetAsync($"/branches/{Guid.NewGuid()}/collections?date=2026-12-01")).StatusCode);
    }
}

[Collection(ApiCollection.Name)]
public class DueReportTests(ApiFixture fx)
{
    private readonly ApiTestHelper api = new(fx.CreateClient());

    [Fact]
    public async Task Due_report_groups_by_program_and_ignores_reversed_payments()
    {
        var branch = await api.CreateBranch();
        var other = await api.CreateBranch();
        var web = await api.CreateProgram(10_000);
        var data = await api.CreateProgram(6_000);

        var a = await api.Enroll(branch.Id, web);
        var b = await api.Enroll(branch.Id, web, discount: 50);   // payable 5000
        var c = await api.Enroll(branch.Id, data);
        await api.Enroll(other.Id, web);                          // another branch: excluded

        await api.PayOk(a.Id, branch.Id, 4_000);
        var reversed = await api.PayOk(b.Id, branch.Id, 1_000);
        await api.Reverse(reversed.Id);                           // does not reduce due
        await api.PayOk(c.Id, other.Id, 6_000);                   // paid at another branch's counter, still c's account

        var report = await api.Http.GetFromJsonAsync<Ledger.Api.Features.Reports.BranchDueReportDto>(
            $"/branches/{branch.Id}/due-report");

        Assert.Equal(3, report!.StudentCount);
        var w = report.Programs.Single(p => p.ProgramId == web.Id);
        Assert.Equal((2, 15_000L, 4_000L, 11_000L), (w.StudentCount, w.TotalPayable, w.TotalPaid, w.TotalDue));
        var d = report.Programs.Single(p => p.ProgramId == data.Id);
        Assert.Equal(0, d.TotalDue);
        Assert.Equal(11_000, report.TotalDue);
    }
}
