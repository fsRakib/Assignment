# Decisions, assumptions and trade-offs

## Architecture

**One modular monolith, not microservices.** The hard requirements (gap-free receipts, never collecting more
than the due, one reversal per payment) are database-transaction problems. Splitting the system would turn them
into distributed transactions for no benefit at this size. The API is stateless, so several instances can run
behind a load balancer; all coordination happens in PostgreSQL. I would only split out reporting if its load
started to hurt payments.

**Stack choices.** ASP.NET Core minimal APIs grouped by feature, EF Core + Npgsql, targets `net8.0` with
`RollForward=Major` so it also runs on newer runtimes. Errors use RFC 7807 problem responses with a human-readable
`detail`; the UI shows that text directly.

## Money rules

- **Whole taka everywhere** (`bigint`). Fractional amounts are rejected with a 400, never rounded silently.
- **Discount** = total fee x percent / 100 on the *total* fee, rounded half up (87.5 -> 88), computed with `decimal`.
  The percent must be 0-100 with at most 2 decimals; more decimals is a 400 instead of being rounded, so what the
  cashier typed is what is stored.
- **Course-wise discount** is only a display breakdown: the total is computed once, then split with a
  largest-remainder rule so the per-course discounts always add up to the total.
- **Fee snapshot.** At enrollment the course fees, discount and payable are copied onto the student
  (`StudentCourses.Fee`, `Students.TotalFee/TotalDiscount/TotalPayable`). Changing a course fee later only affects
  future enrollments. A DB check constraint keeps `payable = fee - discount`.
- **due = payable - sum(non-reversed payments)**, always computed, never stored, so it cannot drift.

## Receipts (the part audits care about)

- Format: **3-digit branch code + 7-digit sequence = 10 digits**. The code comes from a database sequence
  (1-999), so a receipt identifies its branch. Limits: 999 branches and 9,999,999 receipts per branch. Both are
  checked and return a clear 422 rather than overflowing. A longer code or a different split is a one-line change.
- **Gap-free:** each branch row holds `LastReceiptSequence`. A payment does
  `UPDATE Branches SET LastReceiptSequence = LastReceiptSequence + 1 ... RETURNING` in the *same transaction* as the
  payment insert. If anything fails the whole transaction (counter included) rolls back, so no number is skipped.
  A Postgres `SEQUENCE` would not work: sequences are not transactional and leave gaps on rollback.
- **No duplicates:** the row lock serializes numbering per branch, and `ReceiptNumber` has a unique index as a backstop.
- **Trade-off:** payments in one branch queue on that row lock. The lock is taken *last* (after validation) and held for
  just the insert and commit, which was enough for ~135 payments/s in the load test, far above "hundreds a minute".
  Different branches do not block each other.
- A failed payment (for example the 422 for overpaying) never reaches the counter, so it burns no number. A reversed
  payment keeps its number; nothing ever reuses it.

## Concurrency

- Every payment and reversal first runs `SELECT ... FOR UPDATE` on the **student row**. This serializes work per
  student across all instances. Lock order is always student, then branch, so there are no deadlocks.
- Due is re-read *after* taking the lock, so 30 cashiers racing for the last 1,000 taka produce exactly 10 x 100 and
  20 x 422 (covered by a test).
- **Reversal once:** checked under the student lock, with a unique index on `PaymentReversals.PaymentId` as the
  backstop, so 12 simultaneous reversals give one 201 and eleven 409s (tested).
- **Double click / retry:** the UI sends an `Idempotency-Key`, disables the button and ignores clicks while a request
  is in flight. The server stores the key on the payment (unique index); a repeat returns the original receipt with
  200. The key changes whenever the form content changes, so editing the amount can never replay an old payment.
  Reversals need no key because the unique index already makes a second attempt a clean 409.
- **Migrations** run under a Postgres advisory lock so concurrently starting instances do not collide.

## Time

- "Day" means **Asia/Dhaka (UTC+6)**, implemented as a fixed offset. Bangladesh has no daylight saving, and a fixed
  offset avoids Windows/Linux timezone-id differences, so the server's timezone never matters. Timestamps are stored as UTC.
- A `receivedAt` with an offset or `Z` is honoured; one **without** an offset is read as Bangladesh time (never the
  server's local time). The UI sends bare Bangladesh times and formats everything with `Intl` in `Asia/Dhaka`, so the
  cashier's computer timezone is irrelevant.
- `receivedAt` may be at most **30 s** in the future (to tolerate clock drift between the browser and server);
  anything later is a 422. Back-dating is allowed, including before enrollment, because cashiers enter late receipts.

## Reports

- A payment counts on the Dhaka day of its `receivedAt`, in the branch where it was taken. A reversal counts on the
  day it was made, in the *original payment's* branch. A later reversal therefore never changes a past day's report;
  `net = payments - reversals` for the day (can be negative; tested).
- The bonus due report attributes students to the **branch they enrolled at** (not where they paid) and groups by program.

## Other assumptions

- A cashier may take a payment at any branch; the request carries that branch. The student's own branch is where they enrolled.
- Mobile numbers are stored normalized (spaces, dashes, brackets removed), 7-15 digits, optional `+`. **Not unique**:
  siblings or parents often share a phone.
- Branch names and program names are unique; course names are unique within a program. No delete endpoints: a ledger
  should not lose history.
- A student enrolls in one program (courses from that program only) and is created with one `POST`. Enrollment
  cannot be edited afterwards, only corrected via reversals.
- `GET /students` returns everything (no pagination) because the brief specifies the full list; see below.

## Redis

Redis caches only **read-mostly reference data**: the programs/courses list and the branch list (5-minute TTL,
deleted on every write). It is never used for payments, due, receipts or reports, because stale or lost cache data
there would be a money bug. If Redis is down the cache degrades to misses and the API keeps working from PostgreSQL
(verified by stopping Redis). Because the cache is shared, all instances see invalidations.

## Demo data

So a reviewer sees populated screens immediately, an empty database is filled with demo data on startup
(`Seed:DemoData`, default on). It uses `EnrollmentService` and `PaymentService`, the exact code the API uses, rather than
raw inserts, so receipt numbers, due and reversals are genuine. It is guarded by a Postgres advisory lock and an
"any branches exist?" check, so concurrent instances or restarts never seed twice and it never touches a database that
already has data. In production this would be off (`Seed__DemoData=false`) or removed.

## Production changes

- **Authentication and identity.** There is no login (per the brief). Production needs cashier identities, stored on
  every payment and reversal (who took it, who reversed it), plus roles so only admins can change fees or set up programs.
- **Audit log** of fee changes and reversals; immutable (append-only) storage for the ledger tables.
- **Pagination** and server-side search limits on `/students`; indexes already cover name/mobile.
- **Receipts at scale:** if one branch ever needed more than a few hundred payments per second, give each counter
  its own sequence row (per till) with a distinct prefix digit, or batch-allocate ranges, accepting the audit trade-offs.
- **Operations:** run migrations as a separate release step (`Database__MigrateOnStartup=false`), structured logs and
  metrics (payment latency, 422/409 rates, lock waits), connection pool tuning, backups with point-in-time recovery,
  TLS, rate limiting. (Already in place: `/health/live` and `/health/ready`, Dockerfiles with the runtime pinned to
  .NET 8, and CI running both test suites.)
- **Reporting** on a read replica if reports get heavy; a materialised daily summary table if branches grow large.

## Known limits

Things I know about and chose not to build, with the fix if they ever matter:

- **Branch throughput.** Every payment in a branch takes that branch's counter row for a moment, so a branch is capped
  (load test: ~135 req/s with a visible latency tail). Moving the counter to its own narrow table would stop it
  sharing a row with branch data; per-till sequences would lift the cap but change the audit story.
- **Idempotency.** A key is remembered forever and only covers payments. `POST /students` has none, so a retried
  enrollment creates a second student (mobile numbers are deliberately not unique); the UI blocks double clicks.
  Reusing one key for two different students is refused with `idempotency_key_reused`, even when the two requests race.
- **Student list.** `GET /students` is not paginated (the brief asks for the full list) and sums payments per row.
  At tens of thousands of students: keyset pagination, an index on `Payments(StudentId) INCLUDE (Amount)`, and a
  `pg_trgm` index for the name search.
- **Reports** read the live tables on the primary. They take no locks, so they never block payments, but they do use I/O.
  The branch due report groups in SQL (one row per program), not in memory.
- **Cache.** A reader that misses the cache can store an old value just after a writer invalidates it, so reference data
  may be stale for up to the 5-minute TTL. Money paths never read the cache.
- **Branch codes** come from a database sequence, so a failed branch creation can skip a code (only 999 exist). This does
  not affect receipt numbers, which are per-branch counters.
- **Swagger** is always on because the reviewers use it; production would gate it behind configuration.
- **`RollForward=Major`** lets `dotnet run` work on a machine that only has a newer runtime. The container image is pinned
  to the .NET 8 runtime, so deployed behaviour does not drift.

## Testing note

Integration tests need Docker (Testcontainers). On a machine whose only runtime is newer than the target framework
(.NET 11 running a net8.0 test host) the in-memory test server fails inside System.Text.Json, so tests were run with
a .NET 8 SDK; the `TEST_POSTGRES` option exists for environments without Docker access.
