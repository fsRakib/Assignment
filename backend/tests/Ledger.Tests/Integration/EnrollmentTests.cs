using System.Net;
using System.Net.Http.Json;
using Ledger.Api.Features.Catalog;

namespace Ledger.Tests.Integration;

[Collection(ApiCollection.Name)]
public class EnrollmentTests(ApiFixture fx)
{
    private readonly ApiTestHelper api = new(fx.CreateClient());

    [Fact]
    public async Task Enrollment_computes_fee_discount_and_payable()
    {
        var branch = await api.CreateBranch();
        var program = await api.CreateProgram(10_000, 15_000);

        var s = await api.Enroll(branch.Id, program, discount: 15);

        Assert.Equal(25_000, s.TotalFee);
        Assert.Equal(3_750, s.TotalDiscount);
        Assert.Equal(21_250, s.TotalPayable);
        Assert.Equal(21_250, s.Due);
        Assert.Equal(0, s.TotalPaid);
    }

    [Fact]
    public async Task Discount_with_exact_half_taka_rounds_up()
    {
        var branch = await api.CreateBranch();
        var program = await api.CreateProgram(875);

        var s = await api.Enroll(branch.Id, program, discount: 10);   // 87.5 -> 88

        Assert.Equal(88, s.TotalDiscount);
        Assert.Equal(787, s.TotalPayable);
    }

    [Fact]
    public async Task Changing_a_course_fee_does_not_change_already_enrolled_students()
    {
        var branch = await api.CreateBranch();
        var program = await api.CreateProgram(10_000);
        var before = await api.Enroll(branch.Id, program, discount: 10);

        var patch = await api.Http.PatchAsJsonAsync($"/courses/{program.Courses[0].Id}", new { fee = 99_999 });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        var after = await api.Account(before.Id);
        Assert.Equal(10_000, after.TotalFee);
        Assert.Equal(9_000, after.TotalPayable);
        Assert.Equal(10_000, after.Courses[0].Fee);

        // ...but a new student pays the new fee.
        var newcomer = await api.Enroll(branch.Id, program);
        Assert.Equal(99_999, newcomer.TotalFee);
    }

    [Theory]
    [InlineData("12.345")]
    [InlineData("101")]
    [InlineData("-1")]
    public async Task Invalid_discount_is_rejected_with_a_readable_message(string percent)
    {
        var branch = await api.CreateBranch();
        var program = await api.CreateProgram(1_000);

        var res = await api.Http.PostAsync("/students", new StringContent(
            $$"""{"name":"A","mobile":"01712345678","branchId":"{{branch.Id}}","programId":"{{program.Id}}","courseIds":["{{program.Courses[0].Id}}"],"discountPercent":{{percent}}}""",
            System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("Discount", await ApiTestHelper.Detail(res));
    }

    [Fact]
    public async Task Courses_from_another_program_are_rejected()
    {
        var branch = await api.CreateBranch();
        var p1 = await api.CreateProgram(1_000);
        var p2 = await api.CreateProgram(2_000);

        var res = await api.Http.PostAsJsonAsync("/students", new
        {
            name = "A", mobile = "01712345678", branchId = branch.Id, programId = p1.Id,
            courseIds = new[] { p2.Courses[0].Id },
        });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Students_can_be_searched_by_name_or_mobile()
    {
        var branch = await api.CreateBranch();
        var program = await api.CreateProgram(1_000);
        var res = await api.Http.PostAsJsonAsync("/students", new
        {
            name = "Zubayer Findable", mobile = "01999-123 456", branchId = branch.Id, programId = program.Id,
            courseIds = new[] { program.Courses[0].Id },
        });
        res.EnsureSuccessStatusCode();

        var byName = await api.Http.GetFromJsonAsync<List<Ledger.Api.Features.Students.StudentSummaryDto>>("/students?search=findable");
        var byMobile = await api.Http.GetFromJsonAsync<List<Ledger.Api.Features.Students.StudentSummaryDto>>("/students?search=01999123");

        Assert.Single(byName!);
        Assert.Single(byMobile!);
    }

    [Fact]
    public async Task Duplicate_branch_name_returns_409()
    {
        var name = $"Dup {Guid.NewGuid():N}";
        await api.CreateBranch(name);
        var again = await api.Http.PostAsJsonAsync("/branches", new { name });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }
}
