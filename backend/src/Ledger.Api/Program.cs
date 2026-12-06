using Ledger.Api.Common;
using Ledger.Api.Data;
using Ledger.Api.Features.Payments;
using Ledger.Api.Features.Reports;
using Ledger.Api.Features.Setup;
using Ledger.Api.Features.Students;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<LedgerDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException("ConnectionStrings:Postgres is not configured.")));

// Configuration comes from appsettings.json, then environment variables
// (e.g. ConnectionStrings__Postgres, ConnectionStrings__Redis, Cors__Origins).
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var options = ConfigurationOptions.Parse(builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379");
    options.AbortOnConnectFail = false;   // start even if Redis is down; calls degrade to cache misses
    options.ConnectTimeout = 2000;
    options.SyncTimeout = 2000;
    options.AsyncTimeout = 2000;
    return ConnectionMultiplexer.Connect(options);
});
builder.Services.AddSingleton<IReadCache, RedisReadCache>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<EnrollmentService>();
builder.Services.AddScoped<DemoDataSeeder>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
{
    // Framework-generated 400s (e.g. 12.5 sent where a whole number is required) carry
    // technical text. Replace it with something a cashier can act on.
    if (ctx.ProblemDetails is Microsoft.AspNetCore.Http.HttpValidationProblemDetails vp)
    {
        vp.Type = null;
        vp.Title = "Bad request";
        vp.Detail = "Some values are not valid. Amounts and fees must be whole numbers, and all required fields must be filled in.";
        vp.Errors.Clear();
        ctx.ProblemDetails.Extensions.Remove("traceId");
    }
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();

app.MapSetupEndpoints();
app.MapStudentEndpoints();
app.MapPaymentEndpoints();
app.MapCollectionEndpoints();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    await DatabaseMigrator.MigrateAsync(app.Services);
}

// Fills an empty database with realistic demo data so every screen has something to show.
// Turn off with Seed__DemoData=false.
if (app.Configuration.GetValue("Seed:DemoData", true))
{
    await DemoDataSeeder.SeedIfEmptyAsync(app.Services);
}

app.Run();

// Exposed so integration tests can use WebApplicationFactory<Program>.
public partial class Program;
