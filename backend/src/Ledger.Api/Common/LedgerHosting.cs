using Ledger.Api.Data;
using Ledger.Api.Features.Payments;
using Ledger.Api.Features.Reports;
using Ledger.Api.Features.Setup;
using Ledger.Api.Features.Students;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace Ledger.Api.Common;

/// <summary>Composition root, kept out of Program.cs so startup reads as three lines.</summary>
public static class LedgerHosting
{
    public static WebApplicationBuilder AddLedger(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var config = builder.Configuration;

        // Configuration comes from appsettings.json, then environment variables
        // (ConnectionStrings__Postgres, ConnectionStrings__Redis, Cors__Origins__0, Seed__DemoData, ...).
        var postgres = config.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres is not configured.");
        services.AddDbContext<LedgerDbContext>(o => o.UseNpgsql(postgres));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var options = ConfigurationOptions.Parse(config.GetConnectionString("Redis") ?? "localhost:6379");
            options.AbortOnConnectFail = false;   // start even if Redis is down; calls degrade to cache misses
            options.ConnectTimeout = options.SyncTimeout = options.AsyncTimeout = 2000;
            return ConnectionMultiplexer.Connect(options);
        });
        services.AddSingleton<IReadCache, RedisReadCache>();

        // Application services: one per feature, each owning its transactions.
        services.AddScoped<CatalogService>();
        services.AddScoped<EnrollmentService>();
        services.AddScoped<PaymentService>();
        services.AddScoped<ReportService>();
        services.AddScoped<DemoDataSeeder>();

        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            // Framework-generated 400s (e.g. 12.5 sent where a whole number is required) carry
            // technical text. Replace it with something a cashier can act on.
            if (ctx.ProblemDetails is HttpValidationProblemDetails vp)
            {
                vp.Type = null;
                vp.Title = "Bad request";
                vp.Detail = "Some values are not valid. Amounts and fees must be whole numbers, and all required fields must be filled in.";
                vp.Errors.Clear();
                vp.Extensions.Remove("traceId");
                vp.Extensions["code"] = ErrorCodes.InvalidBody;
            }
        });

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();

        var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
        services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));
        return builder;
    }

    public static WebApplication UseLedger(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseSwagger();
        app.UseSwaggerUI();
        app.UseCors();

        app.MapSetupEndpoints();
        app.MapStudentEndpoints();
        app.MapPaymentEndpoints();
        app.MapCollectionEndpoints();
        app.MapHealthEndpoints();
        return app;
    }

    /// <summary>Applies migrations and (on an empty database) demo data. Both are safe with several instances starting at once.</summary>
    public static async Task InitializeLedgerAsync(this WebApplication app)
    {
        if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
            await DatabaseMigrator.MigrateAsync(app.Services);

        // Fills an empty database with realistic demo data so every screen has something to show.
        if (app.Configuration.GetValue("Seed:DemoData", true))
            await DemoDataSeeder.SeedIfEmptyAsync(app.Services);
    }

    private static void MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        // Liveness: the process is up. Orchestrators restart the container if this fails.
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapGet("/health/live", () => Results.Ok(new { status = "ok" }));

        // Readiness: can this instance serve traffic? PostgreSQL is required; Redis is only an optimisation,
        // so it is reported but never makes the instance unready.
        app.MapGet("/health/ready", async Task<Results<Ok<object>, JsonHttpResult<object>>> (
            LedgerDbContext db, IConnectionMultiplexer redis, CancellationToken ct) =>
        {
            var database = await db.Database.CanConnectAsync(ct);
            var cache = redis.IsConnected;
            object body = new { status = database ? "ready" : "unavailable", database = database ? "up" : "down", cache = cache ? "up" : "down" };
            return database ? TypedResults.Ok(body) : TypedResults.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
        });
    }
}
