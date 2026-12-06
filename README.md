# Student Fee & Due Ledger

Branches, programs and courses, student enrollment with discounts, installment payments with
branch receipts, reversals, and daily collection reports.

- **Backend:** C# / ASP.NET Core (targets .NET 8), EF Core, PostgreSQL, Redis. Runs on `http://localhost:8080`.
- **Frontend:** React 19 + TypeScript (Vite).
- Design decisions and trade-offs: [DECISIONS.md](DECISIONS.md). AI usage: [AI_USAGE.md](AI_USAGE.md).
- Branching and release flow (`dev` -> `stage` -> `uat` -> `main`/production): [docs/BRANCHING.md](docs/BRANCHING.md).

## Quick start (one command)

Needs only Docker.

```bash
docker compose up --build
```

Then open **http://localhost:5173** (UI). The API is on http://localhost:8080 (Swagger at `/swagger`).
PostgreSQL, Redis, the API and the UI all start together; the schema and demo data are created automatically.
If port 8080 is busy on your machine, use another one: `API_PORT=8090 docker compose up --build`
(then the API is on 8090 and the UI still on 5173). Stop with `Ctrl+C`; `docker compose down -v` also wipes the data.

## Run from source (for development)

Needs .NET SDK 8+, Node 20+ and Docker (for PostgreSQL and Redis).

```bash
# 1. PostgreSQL (port 5433) and Redis (port 6379)
docker compose up -d postgres redis

# 2. Backend  ->  http://localhost:8080   (Swagger UI at /swagger)
cd backend
dotnet run --project src/Ledger.Api

# 3. Frontend  ->  http://localhost:5173
cd frontend
npm install
npm run dev
```

The database schema is created automatically on first start (migrations run under a Postgres
advisory lock, so several instances can start together), and demo data is loaded (see below). Open the UI, pick a
branch in the top-right dropdown, and look around. To try the setup flow yourself, use **Setup** to create a branch
and a program with courses, then **Enroll** a student.

### Demo data (loaded automatically)

On first start, when the database is empty, the backend loads demo data so every screen has something to show:
4 branches (one with no students), 4 programs (including a 7-course one and a free one), and ~40 students covering
the interesting cases: fully paid, partially paid, unpaid, 100% scholarship, fractional discount (33.33%), a very long
name, payments taken at another branch's counter, payments back-dated over several days, and older payments reversed
today (so the daily report shows reversals on a different day than the original payment). Dates are relative to
today in Bangladesh time. It runs through the same services as the API, so it exercises the real rules.

It only ever runs against an empty database. To start with no data, set `Seed__DemoData=false`; to reload, drop the
database (or `docker compose down -v`) and start again.

### Configuration (environment variables)

| Variable | Default | Purpose |
|---|---|---|
| `ConnectionStrings__Postgres` | `Host=localhost;Port=5433;Database=student_ledger;Username=ledger;Password=ledger` | PostgreSQL |
| `ConnectionStrings__Redis` | `localhost:6379` | Redis |
| `Cors__Origins__0` | `http://localhost:5173` | Allowed frontend origin(s) |
| `Database__MigrateOnStartup` | `true` | Set `false` to run migrations as a separate step |
| `Seed__DemoData` | `true` | Load demo data when the database is empty; `false` to start empty |
| `ASPNETCORE_URLS` / `Urls` | `http://0.0.0.0:8080` | Listen address |
| `VITE_API_URL` (frontend) | `http://localhost:8080` | Backend URL used by the UI |

Example: `ConnectionStrings__Postgres="Host=db;Port=5432;Database=ledger;Username=u;Password=p" dotnet run --project src/Ledger.Api`

> If another program already listens on port 8080 (on some machines `localhost` resolves to IPv6
> first), set `VITE_API_URL=http://127.0.0.1:8080` in `frontend/.env.local`.

## Repository layout

```
backend/    ASP.NET Core API (src/Ledger.Api) and tests (tests/Ledger.Tests)
frontend/   React + TypeScript UI
loadtest/   Concurrency load test script
docs/       Branching and release flow
README.md  DECISIONS.md  AI_USAGE.md   <- start here
```

Backend code is organised by feature (`Features/Catalog`, `Students`, `Payments`, `Reports`), with shared code in
`Common`, the database in `Data` and the entities and fee rules in `Domain`.

New database migration: `cd backend && dotnet tool restore && dotnet ef migrations add <Name> --project src/Ledger.Api`.

## Tests

```bash
cd backend
dotnet test
```

- Unit tests cover the discount rounding rule.
- Integration tests start the real API against a **throw-away PostgreSQL container** (Testcontainers), so Docker
  must be running. They cover rounding, fee snapshots, overpayment races, gap-free receipt numbers under
  concurrency, one-shot reversals, idempotency and Asia/Dhaka day boundaries.
- No Docker access? Point the tests at an empty database whose name contains `test`; the schema is reset on each run:
  `TEST_POSTGRES="Host=...;Database=ledger_test;Username=...;Password=..." dotnet test`

Frontend (pure logic: discount math, money and Dhaka-time formatting, the API error client):

```bash
cd frontend
npm test
```

CI (`.github/workflows/ci.yml`) runs both suites and the production build on `dev`, `stage`, `uat` and `main`.

## Load test (bonus)

```bash
node loadtest/loadtest.mjs http://127.0.0.1:8080 100 10 100   # baseUrl students attemptsPerStudent concurrency
```

It creates its own data, fires concurrent payments (deliberately more than each student owes), then
**verifies** that nobody was overcharged, receipt numbers are `1..N` with no gaps or duplicates, and
`due = payable - paid` for every student.

Result on a laptop (API, PostgreSQL 16 and Redis all in local Docker, 100 students x 10 attempts of ৳150 against a ৳1,000 fee, 100 concurrent clients):

| | |
|---|---|
| Requests | 1,000 (600 accepted `201`, 400 correctly refused `422`) |
| Throughput | ~135 req/s (about 8,000 per minute) |
| Latency | p50 497 ms · p95 2.2 s · p99 3.1 s |
| Invariants | all held: no overpayment, receipts 1–600 contiguous |

Latency is high because every payment in a branch takes the same receipt-counter lock, so they
queue by design (see DECISIONS.md). The brief's load is hundreds of payments per *minute*.
With the database on another machine over Wi-Fi throughput dropped to ~18 req/s, still correct.

## API

| # | Method & path | Purpose |
|---|---|---|
| 1 | `POST /branches` | Create branch |
| 2 | `GET /branches` | List branches |
| 3 | `POST /programs` | Create program with courses |
| 4 | `GET /programs` | Programs with courses and current fees |
| 5 | `PATCH /courses/{courseId}` | Change a course fee |
| 6 | `POST /students` | Enroll a student |
| 7 | `GET /students?search=` | Students with due; search by name or mobile |
| 8 | `GET /students/{studentId}` | Full account |
| 9 | `POST /students/{studentId}/payments` | Take payment (optional `Idempotency-Key` header) |
| 10 | `POST /payments/{paymentId}/reversal` | Reverse a payment |
| 11 | `GET /branches/{branchId}/collections?date=YYYY-MM-DD` | Daily collection |
| bonus | `GET /branches/{branchId}/due-report` | Total due of a branch's students, by program |

Payment body: `{ "amount": 500, "branchId": "<cashier's branch>", "receivedAt": "2026-12-07T14:30:00" }`
(`receivedAt` optional; a time without an offset is read as Bangladesh time).
Errors are RFC 7807 JSON; `detail` is a message written for the end user. Statuses used: 400 invalid input,
404 not found, 409 conflict (duplicate name, already reversed), 422 rule violation (more than due, future time).

## Layout

```
backend/src/Ledger.Api   Domain/ (entities, fee maths) · Data/ (EF Core, migrations) · Features/ (endpoints by area) · Common/
backend/tests            unit + integration tests
frontend/src             api/ (client) · pages/ · components/ · lib/ (formatting, Dhaka time)
loadtest/                load test script
docker-compose.yml       PostgreSQL + Redis for development
```
