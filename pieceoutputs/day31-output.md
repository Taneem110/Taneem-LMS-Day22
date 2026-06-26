Day 31 — Polish: Tests, Perf, Security

════════════════════════════════════════════════════════════
CI Run (green)
════════════════════════════════════════════════════════════
https://github.com/thinkbridge-thinkschool/Taneem-LMS-Day22/actions/runs/28220981421/job/83601998393

Result: PASS — Build & Test green

════════════════════════════════════════════════════════════
Test Coverage at Each Layer
════════════════════════════════════════════════════════════

> dotnet test tests/LeaveManagement.Tests.Unit/... --no-build -c Release

  Passed!  - Failed:     0, Passed:    27, Skipped:     0, Total:    27, Duration: 357 ms
  LeaveManagement.Tests.Unit.dll (net10.0)
  Coverage: 84.8%

> dotnet test tests/LeaveManagement.Tests.Integration/... --no-build -c Release

  Passed!  - Failed:     0, Passed:    22, Skipped:     0, Total:    22, Duration: 1 s
  LeaveManagement.Tests.Integration.dll (net10.0)
  Coverage: 79.4%

> dotnet test tests/LeaveManagement.Tests.Api/... --no-build -c Release

  Passed!  - Failed:     0, Passed:    34, Skipped:     0, Total:    34, Duration: 5 s
  LeaveManagement.Tests.Api.dll (net10.0)
  Coverage: 71.4%

Total: 83 tests — 0 failures
Threshold: 70% per layer (enforced in CI via tests/coverage.runsettings)

════════════════════════════════════════════════════════════
Hot-Path p99 — Before / After Polish
════════════════════════════════════════════════════════════
Hot path: GET /api/v1/leaves/pending?status=Submitted
Method  : 100 sequential requests, same SQLite DB, same auth token

Before
  Two tests were broken — no clean measurement possible.
  Employee_can_submit_leave → 400 (state-isolation bug)
  Non_designated_manager_does_not_see_request → 400 (date calc bug)

After (both bugs fixed)

> dotnet test --filter "Pending_queue_p99_under_200ms" --logger "console;verbosity=detailed"

  GET /pending - p50=2ms  p95=6ms  p99=72ms
  Passed LeaveManagement.Tests.Api.LeaveWorkflowTests.Pending_queue_p99_under_200ms [3 s]

  Gate: p99 < 200 ms — PASS (2.7x headroom)
