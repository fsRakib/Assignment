using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Ledger.Tests.Integration;

[Collection(ApiCollection.Name)]
public class HealthAndErrorTests(ApiFixture fx)
{
    private readonly HttpClient http = fx.CreateClient();

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/live")]
    public async Task Liveness_is_ok(string path) =>
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync(path)).StatusCode);

    [Fact]
    public async Task Readiness_reports_the_database_is_up()
    {
        var res = await http.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ready", body.GetProperty("status").GetString());
        Assert.Equal("up", body.GetProperty("database").GetString());
    }

    [Fact]
    public async Task Malformed_json_gets_a_readable_message_and_a_stable_code()
    {
        var res = await http.PostAsync("/branches", new StringContent("{not json", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("invalid_body", await ApiTestHelper.Code(res));
        Assert.DoesNotContain("Exception", await ApiTestHelper.Detail(await http.PostAsync("/branches",
            new StringContent("{not json", System.Text.Encoding.UTF8, "application/json"))));
    }

    [Fact]
    public async Task Validation_errors_carry_the_validation_code()
    {
        var res = await http.PostAsJsonAsync("/branches", new { name = "" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("validation_failed", await ApiTestHelper.Code(res));
    }

    [Fact]
    public async Task Duplicate_names_carry_the_duplicate_code()
    {
        var name = $"Dup {Guid.NewGuid():N}";
        await http.PostAsJsonAsync("/branches", new { name });

        var again = await http.PostAsJsonAsync("/branches", new { name });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("duplicate_name", await ApiTestHelper.Code(again));
    }
}
