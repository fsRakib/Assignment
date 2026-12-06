# AI usage

**Tool:** Claude Code (Anthropic's CLI agent, Claude Sonnet 5.5) was used for the whole project: reading the brief,
designing the schema and locking strategy, writing backend, tests, frontend and docs, running builds/tests and
making the git commits. The design decisions in DECISIONS.md were reviewed and are the submitter's responsibility.

**Where AI got it wrong, and how it was caught**

1. **Merged with a failing test.** A command chain ran `dotnet test | tail && git commit && git merge`; `tail`
   always succeeds, so a red test run was merged. It was noticed in the printed output (`Failed: 1`), the cause was a
   test bug (xUnit `InlineData` stores `12.34` as a double, so it arrived as `12.3399...`), and it was fixed on a
   separate `fix/` branch by passing decimals as strings.
2. **Health check fooled by another service.** Another program on this machine already answered `/health` on port
   8080 (via IPv6 `localhost`), so a "wait until healthy" loop passed before the API had started and curl returned
   confusing 404s. Found by checking which process owned the port; fixed by waiting on the app's own startup log and
   using `127.0.0.1`.
3. **Assumed Testcontainers would work.** It failed with `NotImplementedException` in Docker.DotNet. A second failure
   followed: a net8.0 test host on the only installed runtime (.NET 11) broke System.Text.Json in the test server.
   Both were found from the first test error output; a private .NET 8 SDK was installed in a scratch folder to run the
   suite the way a reviewer's machine will, and a `TEST_POSTGRES` fallback was added (guarded to databases named `*test*`).
4. **Time-travel test.** The first collections test moved a `FakeTimeProvider` backwards, which is not allowed (and a
   shared clock would be flaky). Rewrote it to back-date the payment instead of moving the clock.
5. **A first-draft payment design to avoid:** using a Postgres `SEQUENCE` for receipts would leave gaps on rollback;
   this was ruled out in design (see DECISIONS.md) and replaced by a locked counter row.

**What was verified by running it:** unit and integration tests (61 passing on .NET 8, including concurrent
overpayment, receipt gap-free, double-reversal and Dhaka day-boundary cases), a manual API session with curl, the
load test, and Redis being stopped mid-run.

**What was not verified:** the React screens were type-checked and built but **not clicked through in a browser**
(the browser automation extension was unavailable in the session). Treat the UI as untested by hand.
