using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LeaveManagement.Tests.Api;

/// <summary>
/// HTTP-layer tests using WebApplicationFactory — exercises the real ASP.NET pipeline,
/// JWT auth, and EF Core against a temp SQLite database.
/// </summary>
public class LeaveWorkflowTests(ApiWebApplicationFactory factory)
    : IClassFixture<ApiWebApplicationFactory>
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task<string> LoginAsync(string email, string password = "ThinkSchool@123")
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email, password });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("token").GetString()!;
    }

    private HttpClient ClientFor(string token)
    {
        var c = factory.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    // Returns (Monday, Tuesday) in the week that is at least weeksAhead*7 days away.
    // Pinning to Monday→Tuesday ensures exactly 2 calendar days regardless of today's
    // day-of-week — this keeps Casual leave within its 3-calendar-day cap and prevents
    // Friday→Monday spans from blowing up the constraint.
    private static (DateOnly from, DateOnly to) FutureWeekdays(int weeksAhead = 2)
    {
        var d = DateOnly.FromDateTime(DateTime.Today.AddDays(weeksAhead * 7));
        while (d.DayOfWeek != DayOfWeek.Monday) d = d.AddDays(1);
        return (d, d.AddDays(1)); // Monday + Tuesday = 2 calendar days
    }

    // ── Submit ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Employee_can_submit_leave_and_gets_back_an_id()
    {
        // Use Zara (Director, no manager above her) — her Annual balance is untouched
        // by all other tests regardless of execution order, making this test idempotent.
        var token = await LoginAsync("zara.ahmed@thinkschool.pk");
        var (from, to) = FutureWeekdays(2);

        var res = await ClientFor(token).PostAsJsonAsync("/api/v1/leaves",
            new { leaveType = "Annual", fromDate = from.ToString("yyyy-MM-dd"), toDate = to.ToString("yyyy-MM-dd") });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var id = await res.Content.ReadFromJsonAsync<Guid>();
        Assert.NotEqual(Guid.Empty, id);
    }

    // ── Pending queue scoping ─────────────────────────────────────────────────

    [Fact]
    public async Task Designated_manager_sees_submitted_request_in_pending_queue()
    {
        // Ahmed's designated manager is Sara Khan
        var ahmedToken = await LoginAsync("ahmed.raza@thinkschool.pk");
        var (from, to) = FutureWeekdays(4);
        var submitRes = await ClientFor(ahmedToken).PostAsJsonAsync("/api/v1/leaves",
            new { leaveType = "Sick", fromDate = from.ToString("yyyy-MM-dd"), toDate = to.ToString("yyyy-MM-dd") });
        submitRes.EnsureSuccessStatusCode();
        var leaveId = await submitRes.Content.ReadFromJsonAsync<Guid>();

        var saraToken = await LoginAsync("sara.khan@thinkschool.pk");
        var pendingRes = await ClientFor(saraToken)
            .GetAsync("/api/v1/leaves/pending?status=Submitted");

        pendingRes.EnsureSuccessStatusCode();
        var body = await pendingRes.Content.ReadFromJsonAsync<JsonElement>();
        var items = body.GetProperty("items").EnumerateArray().ToArray();
        Assert.NotEmpty(items);
        Assert.Contains(items, r => r.GetProperty("id").GetGuid() == leaveId);
    }

    [Fact]
    public async Task Non_designated_manager_does_not_see_request_in_pending_queue()
    {
        // Ahmed's manager is Sara — Ali Hassan should NOT see Ahmed's requests
        var ahmedToken = await LoginAsync("ahmed.raza@thinkschool.pk");
        var (from, to) = FutureWeekdays(8);
        var submitRes = await ClientFor(ahmedToken).PostAsJsonAsync("/api/v1/leaves",
            new { leaveType = "Casual", fromDate = from.ToString("yyyy-MM-dd"), toDate = to.ToString("yyyy-MM-dd") });
        submitRes.EnsureSuccessStatusCode();
        var leaveId = await submitRes.Content.ReadFromJsonAsync<Guid>();

        var aliToken = await LoginAsync("ali.hassan@thinkschool.pk");
        var pendingRes = await ClientFor(aliToken)
            .GetAsync("/api/v1/leaves/pending?status=Submitted");

        pendingRes.EnsureSuccessStatusCode();
        var body = await pendingRes.Content.ReadFromJsonAsync<JsonElement>();
        var items = body.GetProperty("items").EnumerateArray().ToArray();
        Assert.DoesNotContain(items, r => r.GetProperty("id").GetGuid() == leaveId);
    }

    // ── E2E happy path ────────────────────────────────────────────────────────

    [Fact]
    public async Task Full_approval_flow_employee_submit_manager_approve_hr_approve()
    {
        // 1. Employee submits leave
        var ahmedToken = await LoginAsync("ahmed.raza@thinkschool.pk");
        var (from, to) = FutureWeekdays(6);
        var submitRes = await ClientFor(ahmedToken).PostAsJsonAsync("/api/v1/leaves",
            new { leaveType = "Annual", fromDate = from.ToString("yyyy-MM-dd"), toDate = to.ToString("yyyy-MM-dd") });
        submitRes.EnsureSuccessStatusCode();
        var leaveId = await submitRes.Content.ReadFromJsonAsync<Guid>();

        // 2. Sara Khan (designated manager) approves at manager stage
        var saraToken = await LoginAsync("sara.khan@thinkschool.pk");
        var managerApproveRes = await ClientFor(saraToken)
            .PatchAsJsonAsync($"/api/v1/leaves/{leaveId}/manager-approve",
                new { comment = "Approved — looks good." });
        Assert.Equal(HttpStatusCode.NoContent, managerApproveRes.StatusCode);

        // 3. HR (Usman Ali) approves at HR stage
        var usmanToken = await LoginAsync("usman.ali@thinkschool.pk");
        var hrApproveRes = await ClientFor(usmanToken)
            .PatchAsJsonAsync($"/api/v1/leaves/{leaveId}/hr-approve",
                new { comment = "HR approved." });
        Assert.Equal(HttpStatusCode.NoContent, hrApproveRes.StatusCode);

        // 4. Verify final status
        var detailRes = await ClientFor(ahmedToken)
            .GetAsync($"/api/v1/leaves/{leaveId}/detail");
        detailRes.EnsureSuccessStatusCode();
        var detail = await detailRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("HrApproved", detail.GetProperty("status").GetString());
    }

    // ── Perf: p99 of the hottest read path ───────────────────────────────────

    [Fact]
    public async Task Pending_queue_p99_under_200ms()
    {
        var token  = await LoginAsync("sara.khan@thinkschool.pk");
        var client = ClientFor(token);

        // Warm up JIT and middleware pipeline before measuring — without this the first
        // request compiles all the LINQ/EF code paths and blows the p99 budget.
        for (var w = 0; w < 10; w++)
            await client.GetAsync("/api/v1/leaves/pending?status=Submitted");

        const int n = 200;
        var timings = new long[n]; // n=200 so p99 = index 198 (2nd-worst), not a single-sample spike
        for (var i = 0; i < n; i++)
        {
            var sw = Stopwatch.StartNew();
            var res = await client.GetAsync("/api/v1/leaves/pending?status=Submitted");
            sw.Stop();
            res.EnsureSuccessStatusCode();
            timings[i] = sw.ElapsedMilliseconds;
        }

        Array.Sort(timings);
        var p50 = timings[(int)(n * 0.50)];
        var p95 = timings[(int)(n * 0.95)];
        var p99 = timings[(int)(n * 0.99)];

        // Log so it shows in the test output
        Console.WriteLine($"GET /pending — p50={p50}ms  p95={p95}ms  p99={p99}ms");

        Assert.True(p99 < 200,
            $"p99 was {p99}ms — expected < 200ms. p50={p50}ms p95={p95}ms");
    }
}
