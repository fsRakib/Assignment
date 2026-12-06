using System.Data.Common;
using Ledger.Api.Common;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Ledger.Api.Features.Payments;

/// <summary>
/// Money-moving operations. Both run in one transaction that first locks the student row
/// (SELECT ... FOR UPDATE), so two cashiers - on one instance or many - cannot interleave
/// payments/reversals for the same student. Lock order is always student, then branch.
/// </summary>
public class PaymentService(LedgerDbContext db, TimeProvider clock, ILogger<PaymentService> logger)
{
    // Allow a little client clock drift when the UI sends its own "now".
    private static readonly TimeSpan FutureTolerance = TimeSpan.FromSeconds(30);
    private const long MaxReceiptSequence = 9_999_999; // 7 digits after the 3-digit branch code

    public async Task<(ReceiptDto Receipt, bool Created)> TakePaymentAsync(
        Guid studentId, TakePaymentRequest req, string? idempotencyKey, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var v = new Validator();
        v.Check(req.Amount is > 0, "Amount must be a whole number of taka greater than 0.");
        v.Check(req.BranchId is not null, "Branch is required.");
        DateTimeOffset receivedAt = now;
        if (!string.IsNullOrWhiteSpace(req.ReceivedAt))
        {
            if (!DhakaTime.TryParseTimestamp(req.ReceivedAt, out receivedAt))
                v.Check(false, "Received time is not a valid date and time.");
            else if (receivedAt > now + FutureTolerance)
                throw ApiException.Unprocessable("Received time cannot be in the future.", ErrorCodes.FutureReceivedAt);
        }
        if (idempotencyKey is { Length: > 100 }) v.Check(false, "Idempotency-Key is too long.");
        v.ThrowIfInvalid();

        var amount = req.Amount!.Value;
        var branchId = req.BranchId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // 1. Serialize everything for this student.
        var payable = await LockStudentAsync(studentId, ct)
            ?? throw ApiException.NotFound("Student not found.", ErrorCodes.StudentNotFound);

        // 2. Retried request (double click, network retry): return the original receipt.
        if (!string.IsNullOrEmpty(idempotencyKey))
        {
            var existing = await db.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.IdempotencyKey == idempotencyKey, ct);
            if (existing is not null)
            {
                if (existing.StudentId != studentId)
                    throw ApiException.Conflict("This request key was already used for a different payment.", ErrorCodes.IdempotencyKeyReused);
                return (await ToReceiptAsync(existing, payable, ct), false);
            }
        }

        // 3. Never accept more than the student still owes.
        var paid = await PaidAsync(studentId, ct);
        var due = payable - paid;
        if (amount > due)
            throw due == 0
                ? ApiException.Unprocessable("This student has no due left. Nothing more can be collected.", ErrorCodes.NothingDue)
                : ApiException.Unprocessable($"Amount ৳{amount:N0} is more than the due ৳{due:N0}. Enter {due:N0} or less.", ErrorCodes.DueExceeded);

        // 4. Take the next receipt number last, so the branch lock is held as briefly as possible.
        var (code, sequence) = await NextReceiptAsync(branchId, ct);
        if (sequence > MaxReceiptSequence)
            throw ApiException.Unprocessable("This branch has used all its receipt numbers.", ErrorCodes.ReceiptNumbersExhausted);

        var payment = new Payment
        {
            Id = Guid.NewGuid(), StudentId = studentId, BranchId = branchId, Amount = amount,
            ReceiptNumber = $"{code:D3}{sequence:D7}",
            ReceivedAt = receivedAt.ToUniversalTime(), CreatedAt = now,
            IdempotencyKey = string.IsNullOrEmpty(idempotencyKey) ? null : idempotencyKey,
        };
        db.Payments.Add(payment);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (!string.IsNullOrEmpty(idempotencyKey) && IsIdempotencyKeyViolation(e))
        {
            // Another request, for a different student (so holding a different lock), won the same key
            // between our check above and this insert. The transaction rolls back, receipt counter included.
            throw ApiException.Conflict("This request key was already used for a different payment.", ErrorCodes.IdempotencyKeyReused);
        }
        await tx.CommitAsync(ct);   // counter + payment commit together, or neither does

        logger.LogInformation("Payment accepted: receipt {Receipt} amount {Amount} student {StudentId} branch {BranchId} receivedAt {ReceivedAt:o}",
            payment.ReceiptNumber, amount, studentId, branchId, payment.ReceivedAt);

        return (await ToReceiptAsync(payment, payable, ct, paid + amount), true);
    }

    public async Task<ReversalResultDto> ReverseAsync(Guid paymentId, ReverseRequest req, CancellationToken ct)
    {
        var v = new Validator();
        var reason = v.RequireText(req.Reason, "Reason", 500);
        v.ThrowIfInvalid();

        // Read outside the transaction on purpose: a payment never changes after it is created, so the
        // student and branch ids cannot go stale. Everything that can change is re-checked under the lock below.
        var payment = await db.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == paymentId, ct)
            ?? throw ApiException.NotFound("Payment not found.", ErrorCodes.PaymentNotFound);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payable = await LockStudentAsync(payment.StudentId, ct)
            ?? throw ApiException.NotFound("Student not found.", ErrorCodes.StudentNotFound);

        // Checked under the student lock; the unique index on PaymentId is the backstop.
        if (await db.PaymentReversals.AnyAsync(r => r.PaymentId == paymentId, ct))
            throw ApiException.Conflict($"Receipt {payment.ReceiptNumber} has already been reversed.", ErrorCodes.AlreadyReversed);

        var reversal = new PaymentReversal
        {
            Id = Guid.NewGuid(), PaymentId = paymentId, BranchId = payment.BranchId,
            Reason = reason, ReversedAt = clock.GetUtcNow(),
        };
        db.PaymentReversals.Add(reversal);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        logger.LogInformation("Payment reversed: receipt {Receipt} amount {Amount} student {StudentId} branch {BranchId} reason {Reason}",
            payment.ReceiptNumber, payment.Amount, payment.StudentId, payment.BranchId, reason);

        var paid = await PaidAsync(payment.StudentId, ct);
        return new ReversalResultDto(reversal.Id, paymentId, payment.ReceiptNumber, payment.Amount,
            reason, reversal.ReversedAt, payment.BranchId, paid, payable - paid);
    }

    // ---- helpers -------------------------------------------------------------------------

    /// <summary>Locks the student row until the transaction ends. Returns TotalPayable, or null if missing.</summary>
    private async Task<long?> LockStudentAsync(Guid studentId, CancellationToken ct)
    {
        await using var cmd = CreateCommand(
            "SELECT \"TotalPayable\" FROM \"Students\" WHERE \"Id\" = @id FOR UPDATE", studentId);
        var result = await cmd.ExecuteScalarAsync(ct);
        return result is null or DBNull ? null : (long)result;
    }

    /// <summary>Atomically bumps the branch counter and returns (branch code, new sequence).</summary>
    private async Task<(int Code, long Sequence)> NextReceiptAsync(Guid branchId, CancellationToken ct)
    {
        await using var cmd = CreateCommand(
            "UPDATE \"Branches\" SET \"LastReceiptSequence\" = \"LastReceiptSequence\" + 1 " +
            "WHERE \"Id\" = @id RETURNING \"Code\", \"LastReceiptSequence\"", branchId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) throw ApiException.BadRequest("The selected branch does not exist.", ErrorCodes.BranchNotFound);
        return (reader.GetInt32(0), reader.GetInt64(1));
    }

    private async Task<long> PaidAsync(Guid studentId, CancellationToken ct) =>
        await db.Payments.Where(p => p.StudentId == studentId && p.Reversal == null)
            .SumAsync(p => (long?)p.Amount, ct) ?? 0L;

    private static bool IsIdempotencyKeyViolation(DbUpdateException e) =>
        e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: { } name }
        && name.Contains("IdempotencyKey", StringComparison.Ordinal);

    private async Task<ReceiptDto> ToReceiptAsync(Payment p, long payable, CancellationToken ct, long? paid = null)
    {
        var totalPaid = paid ?? await PaidAsync(p.StudentId, ct);
        var branchName = await db.Branches.AsNoTracking().Where(b => b.Id == p.BranchId).Select(b => b.Name).FirstAsync(ct);
        return new ReceiptDto(p.Id, p.StudentId, p.ReceiptNumber, p.Amount, p.ReceivedAt,
            p.BranchId, branchName, payable, totalPaid, payable - totalPaid);
    }

    private DbCommand CreateCommand(string sql, Guid id)
    {
        var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        cmd.CommandText = sql;
        var p = cmd.CreateParameter();
        p.ParameterName = "id";
        p.Value = id;
        cmd.Parameters.Add(p);
        return cmd;
    }
}
