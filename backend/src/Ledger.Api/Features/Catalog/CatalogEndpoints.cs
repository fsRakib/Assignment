namespace Ledger.Api.Features.Catalog;

public static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/branches", async (CreateBranchRequest req, CatalogService catalog, CancellationToken ct) =>
        {
            var branch = await catalog.CreateBranchAsync(req, ct);
            return Results.Created($"/branches/{branch.Id}", branch);
        });
        app.MapGet("/branches", async (CatalogService catalog, CancellationToken ct) =>
            Results.Ok(await catalog.ListBranchesAsync(ct)));

        app.MapPost("/programs", async (CreateProgramRequest req, CatalogService catalog, CancellationToken ct) =>
        {
            var program = await catalog.CreateProgramAsync(req, ct);
            return Results.Created($"/programs/{program.Id}", program);
        });
        app.MapGet("/programs", async (CatalogService catalog, CancellationToken ct) =>
            Results.Ok(await catalog.ListProgramsAsync(ct)));

        app.MapPatch("/courses/{courseId:guid}", async (Guid courseId, UpdateCourseFeeRequest req, CatalogService catalog, CancellationToken ct) =>
            Results.Ok(await catalog.UpdateCourseFeeAsync(courseId, req, ct)));
    }
}
