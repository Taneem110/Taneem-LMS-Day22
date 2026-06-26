Day 32 — Ship + Demo + Postmortem

════════════════════════════════════════════════════════════
Live URL
════════════════════════════════════════════════════════════
https://brave-sky-0e711580f.7.azurestaticapps.net/login

════════════════════════════════════════════════════════════
Demo Recording
════════════════════════════════════════════════════════════
https://drive.google.com/file/d/1RdRO4emCNBLM4Cx9T8vOFDXWjU6IbOCJ/view?usp=sharing

Full flow covered: Employee submits → Manager approves → HR final approval →
balance deducted → in-app notifications fire throughout.

════════════════════════════════════════════════════════════
Postmortem
════════════════════════════════════════════════════════════

── What I'd do differently ─────────────────────────────────

1. Use EF Core migrations from day one, not EnsureCreated.
   EnsureCreated creates the schema but never tracks it. Every time a new
   column was added (RejectionReason, DesignatedManagerId) I had to write
   idempotent SQL patches that run at startup. With migrations, that is one
   command. I lost hours to schema drift that migrations would have prevented.

2. Pin all frontend dependencies at project creation.
   I added @angular/animations late in the project and npm installed the wrong
   major version (20.x against an Angular 21 project). It only blew up in CI
   because the CI environment does a clean install. The fix was a one-liner
   but it burned a deploy cycle. Running ng add or checking peer versions at
   setup time costs nothing.

3. Set the production API URL in the environment file before writing the first
   service call. The login 405 error on the live site happened because
   auth.service.ts used a relative /api/auth/login URL that resolves to the
   SWA domain instead of the Container App. Every other service was using
   environment.apiBase correctly — auth was the one exception I missed.
   A single environment audit before the first deploy would have caught it.

── What the hardest bug taught me ──────────────────────────

The hardest bug was the cache invalidation failure in the integration test:
Designated_manager_sees_submitted_request_in_pending_queue.

The manager submitted a leave request and then immediately queried the
pending queue — but the cached empty result from before the submit was
still being served. IMemoryCache has no built-in way to evict by prefix,
so calling cache.Remove("pending:*") does not work.

The fix was LeaveCacheInvalidator: a singleton that holds a
CancellationTokenSource. Every cache.Set call registers the current token
via AddExpirationToken(invalidator.GetChangeToken()). Any mutation calls
Invalidate(), which cancels the token — this atomically evicts every
entry that registered it, regardless of key name.

What it taught me: caching and mutation are a contract. The moment you
cache a read, every write path that can invalidate that read must explicitly
do so. It is easy to add caching to reads and forget to touch the writes —
especially when writes are scattered across seven different endpoints.
Writing the test first made the bug visible immediately instead of it
silently serving stale data in production.

── What I'm proudest of ────────────────────────────────────

The thing I'm proudest of is that the system is genuinely complete — not
a prototype with happy-path shortcuts.

The approval workflow enforces a real state machine: you cannot HR-approve
a request that was not manager-approved first, a manager cannot approve
their own request, balance is only deducted at HR approval and restored on
cancellation, and top-of-hierarchy employees skip the manager stage
automatically. Every one of these rules is tested.

The architecture reflects that: domain logic in the domain layer, commands
and queries in the application layer, EF Core and Service Bus in
infrastructure, and a thin Minimal API host on top. The 83 tests cover all
three layers independently.

Shipping this — clean architecture, CQRS, outbox pattern, IMemoryCache
with change-token invalidation, Angular signals, deployed on Azure Container
Apps and Static Web Apps — in 32 days from scratch is the thing I'd point
to.
