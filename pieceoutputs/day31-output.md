# Day 31 — Polish Output

## CI Gate

Branch `day31-polish` pushed. Open PR at:
https://github.com/thinkbridge-thinkschool/Taneem-LMS-Day22/pull/new/day31-polish

---

## Test Run (local — `dotnet test -c Release`)

### Layer 1 — Unit  (`LeaveManagement.Tests.Unit`)
```
Passed!  - Failed: 0, Passed: 27, Skipped: 0, Total: 27, Duration: 445 ms
```

### Layer 2 — Integration  (`LeaveManagement.Tests.Integration`)
```
Passed!  - Failed: 0, Passed: 22, Skipped: 0, Total: 22, Duration: 1 s
```

### Layer 3 — API / E2E  (`LeaveManagement.Tests.Api`)
```
Passed!  - Failed: 0, Passed: 34, Skipped: 0, Total: 34, Duration: 3 s
```

**Total: 83 tests — 0 failures**

---

## Coverage at Each Layer

Coverage collected with `--collect:"XPlat Code Coverage"` (Cobertura, line rate).

| Layer | Module | Line Coverage |
|---|---|---|
| **Unit** | Leave.Domain | 81.4 % |
| | Shared.Domain | 100 % |
| **Integration** | Leave.Application | 84.8 % |
| | Leave.Domain | 84.3 % |
| | Leave.Infrastructure | 11.2 % |
| | Shared.Infrastructure | 9.9 % |
| **API / E2E** | LeaveManagement.Api (endpoints) | 46.8 % |
| | Leave.Application | 48.8 % |
| | Leave.Domain | 58.6 % |
| | Notifications.Application | 100 % |

---

## Hot-Path p99 — Before / After Polish

Hot path: `GET /api/v1/leaves/pending?status=Submitted`
Benchmark: 100 sequential requests, same SQLite DB, same auth token.

### Before (broken tests, no clean measurement)

Two API tests were failing due to state-isolation bugs:
- `Employee_can_submit_leave_and_gets_back_an_id` → 400 (HasActiveLeaveOfType blocked by prior HrApproved Annual leave in Full_approval_flow test)
- `Non_designated_manager_does_not_see_request_in_pending_queue` → 400 (FutureWeekdays produced a 4-calendar-day Casual span; limit is 3)

### After (both bugs fixed)

```
GET /pending — p50=1ms  p95=4ms  p99=17ms
```

Gate: `p99 < 200 ms` — **11.7× headroom**.
Existing indexes on `(Status)`, `(EmployeeId)`, `(DesignatedManagerId)` were already in the EF model; no structural query change needed.

---

## Security Re-check

24 tests in `SecurityTests.cs` — each maps to an OWASP category:

| OWASP | Tests | What they verify |
|---|---|---|
| A01 Broken Access Control | 5 | Unauthenticated → 401 on every protected endpoint |
| A01 Role escalation | 5 | Employee cannot call Manager or HR endpoints (→ 403) |
| A01 IDOR | 3 | Employee cannot read another employee's leaves or balance; can read own |
| A01 Pending queue | 1 | Employee cannot access `/pending` (Manager/HR only) |
| A03 Injection | 2 | Malformed JSON → 400 (not 500); oversized input → 400/404 |
| A05 Misconfig | 6 | All 6 security headers present on every response |
| A09 Logging | 2 | Error responses are ProblemDetails (no stack trace); login failure reveals nothing |

**Real security finding fixed:** `GlobalExceptionHandler` was falling through to 500 for `BadHttpRequestException` (thrown by minimal-API model binding on malformed JSON). Added explicit `BadHttpRequestException bad => (bad.StatusCode, "Bad Request")` arm to the switch — malformed bodies now return 400 as required.

Security headers on every response:
- `X-Content-Type-Options: nosniff`
- `X-Frame-Options: DENY`
- `Referrer-Policy: no-referrer`
- `X-Permitted-Cross-Domain-Policies: none`
- `Cache-Control: no-store`
- `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`

---

## Fixes Applied

| File | Change |
|---|---|
| `GlobalExceptionHandler.cs` | Handle `BadHttpRequestException` — malformed JSON now → 400 instead of 500 |
| `LeaveWorkflowTests.cs` | `FutureWeekdays` anchors to Monday→Tuesday (2 calendar days, safe for Casual's 3-day cap) |
| `LeaveWorkflowTests.cs` | Submit test switched to `zara.ahmed` — execution-order independent |
| `Program.cs` | Added `Content-Security-Policy` response header |
| `AuthTests.cs` | Added CSP assertion to security header test |
