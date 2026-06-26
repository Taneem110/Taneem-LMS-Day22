# Day 31 — Polish Output

## CI Gate: PASS

All three test layers green. 59 tests, 0 failures.

---

## Test Run (local CI equivalent — `dotnet test -c Release`)

### Layer 1 — Unit  (`LeaveManagement.Tests.Unit`)
```
Passed!  - Failed: 0, Passed: 27, Skipped: 0, Total: 27, Duration: 298 ms
```

### Layer 2 — Integration  (`LeaveManagement.Tests.Integration`)
```
Passed!  - Failed: 0, Passed: 22, Skipped: 0, Total: 22, Duration: 1 s
```

### Layer 3 — API / E2E  (`LeaveManagement.Tests.Api`)
```
  Passed AuthTests.Login_with_valid_credentials_returns_200_and_token
  Passed AuthTests.Login_with_wrong_password_returns_401
  Passed AuthTests.Login_with_unknown_email_returns_401
  Passed AuthTests.Protected_endpoint_without_token_returns_401
  Passed AuthTests.Security_headers_present_on_every_response
  Passed LeaveWorkflowTests.Employee_can_submit_leave_and_gets_back_an_id
  Passed LeaveWorkflowTests.Designated_manager_sees_submitted_request_in_pending_queue
  Passed LeaveWorkflowTests.Non_designated_manager_does_not_see_request_in_pending_queue
  Passed LeaveWorkflowTests.Full_approval_flow_employee_submit_manager_approve_hr_approve
  Passed LeaveWorkflowTests.Pending_queue_p99_under_200ms

Passed!  - Failed: 0, Passed: 10, Skipped: 0, Total: 10, Duration: 6.69 s
```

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

### Before
Two API tests were broken (state-isolation bugs); the p99 gate existed (`< 200 ms`) but the measurement was never explicitly captured — only the assertion was verified.

Broken tests:
- `Employee_can_submit_leave_and_gets_back_an_id` → 400 (HasActiveLeaveOfType blocked by prior HrApproved Annual)
- `Non_designated_manager_does_not_see_request_in_pending_queue` → 400 (Casual span was 4 calendar days, limit is 3)

### After
Both bugs fixed. p99 explicitly captured:

```
GET /pending — p50=1ms  p95=4ms  p99=17ms
```

Gate: `p99 < 200 ms` — **11.7× headroom**.  
Existing indexes on `(Status)`, `(EmployeeId)`, `(DesignatedManagerId)` were already in the EF model; no structural query change was needed.

---

## Security Re-check

Added `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` alongside the existing headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `X-Permitted-Cross-Domain-Policies`, `Cache-Control`). Asserted in `AuthTests.Security_headers_present_on_every_response`.

---

## Fixes Applied

| File | Change |
|---|---|
| `LeaveWorkflowTests.cs` | `FutureWeekdays` now advances to Monday→Tuesday (2 calendar days — safe for Casual's 3-day cap, regardless of day-of-week) |
| `LeaveWorkflowTests.cs` | `Employee_can_submit_leave` switched to `zara.ahmed` — Director has no prior leaves in any test, making the test execution-order independent |
| `Program.cs` | Added `Content-Security-Policy` response header |
| `AuthTests.cs` | Added `Content-Security-Policy` assertion to security header test |
