using Ledger.Api.Common;

var builder = WebApplication.CreateBuilder(args);
builder.AddLedger();

var app = builder.Build();
app.UseLedger();
await app.InitializeLedgerAsync();
app.Run();

// Exposed so integration tests can use WebApplicationFactory<Program>.
public partial class Program;
