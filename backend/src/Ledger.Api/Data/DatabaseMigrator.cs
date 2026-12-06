using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Data;

public static class DatabaseMigrator
{
    // Arbitrary constant shared by all instances.
    private const long MigrationLockKey = 727_274_001;

    /// <summary>
    /// Applies pending migrations. A Postgres advisory lock makes this safe when several
    /// instances start at the same time: one migrates, the others wait, then find nothing to do.
    /// </summary>
    public static async Task MigrateAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_lock({0})", [MigrationLockKey], ct);
            try { await db.Database.MigrateAsync(ct); }
            finally { await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock({0})", [MigrationLockKey], ct); }
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }
}
