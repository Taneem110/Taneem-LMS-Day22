using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace LeaveManagement.Tests.Api;

/// <summary>
/// Security re-check — exercises auth, authorisation, IDOR, input validation, and
/// error-handling hygiene via the full ASP.NET pipeline (WebApplicationFactory).
/// Each test targets a specific OWASP category so findings map back to the standard.
/// </summary>
public class SecurityTests(ApiWebApplicationFactory factory)
    : IClassFixture<ApiWebApplicationFactory>
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task<string> LoginAsync(string email, string password = "ThinkSchool@123")
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email, password });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("token").GetString()!;
    }

    private HttpClient Auth(string token)
    {
        var c = factory.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    // ── A01: Broken Access Control — unauthenticated ─────────────────────────

    [Theory]
    [InlineData("GET",    "/api/v1/leaves/pending?status=Submitted")]
    [InlineData("GET",    "/api/v1/employees")]
    [InlineData("POST",   "/api/v1/leaves")]
    [InlineData("PATCH",  "/api/v1/leaves/00000000-0000-0000-0000-000000000001/manager-approve")]
    [InlineData("PATCH",  "/api/v1/leaves/00000000-0000-0000-0000-000000000001/hr-approve")]
    public async Task Unauthenticated_request_to_protected_endpoint_returns_401(string method, string url)
    {
        var req = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PATCH")
            req.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        var res = await factory.CreateClient().SendAsync(req);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── A01: Role escalation — Employee cannot reach Manager/HR endpoints ────

    [Fact]
    public async Task Employee_cannot_approve_as_manager()
    {
        var token = await LoginAsync("ahmed.raza@thinkschool.pk"); // role=Employee
        var res   = await Auth(token).PatchAsJsonAsync(
            "/api/v1/leaves/00000000-0000-0000-0000-000000000001/manager-approve",
            new { comment = "Escalation attempt" });

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Employee_cannot_approve_as_hr()
    {
        var token = await LoginAsync("ahmed.raza@thinkschool.pk"); // role=Employee
        var res   = await Auth(token).PatchAsJsonAsync(
            "/api/v1/leaves/00000000-0000-0000-0000-000000000001/hr-approve",
            new { comment = "Escalation attempt" });

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Employee_cannot_reject_as_manager()
    {
        var token = await LoginAsync("ahmed.raza@thinkschool.pk");
        var res   = await Auth(token).PatchAsJsonAsync(
            "/api/v1/leaves/00000000-0000-0000-0000-000000000001/manager-reject",
            new { reason = "Escalation attempt" });

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Employee_cannot_reject_as_hr()
    {
        var token = await LoginAsync("ahmed.raza@thinkschool.pk");
        var res   = await Auth(token).PatchAsJsonAsync(
            "/api/v1/leaves/00000000-0000-0000-0000-000000000001/hr-reject",
            new { reason = "Escalation attempt" });

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    // Manager cannot call HR-only endpoint
    [Fact]
    public async Task Manager_cannot_approve_as_hr()
    {
        var token = await LoginAsync("sara.khan@thinkschool.pk"); // role=Manager
        var res   = await Auth(token).PatchAsJsonAsync(
            "/api/v1/leaves/00000000-0000-0000-0000-000000000001/hr-approve",
            new { comment = "Escalation attempt" });

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    // ── A01: IDOR — employee cannot read another employee's leaves ───────────

    [Fact]
    public async Task Employee_cannot_read_another_employees_leave_list()
    {
        // Ahmed is a0000000-…-0003 is Ali; Ahmed cannot query Ali's leaves
        var ahmedToken = await LoginAsync("ahmed.raza@thinkschool.pk");
        var aliId      = Guid.Parse("a0000000-0000-0000-0000-000000000003");

        var res = await Auth(ahmedToken).GetAsync($"/api/v1/leaves/{aliId}");

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Employee_cannot_read_another_employees_balance()
    {
        var ahmedToken = await LoginAsync("ahmed.raza@thinkschool.pk");
        var aliId      = Guid.Parse("a0000000-0000-0000-0000-000000000003");

        var res = await Auth(ahmedToken).GetAsync($"/api/v1/leaves/{aliId}/balance");

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Employee_can_read_own_leave_list()
    {
        var ahmedToken = await LoginAsync("ahmed.raza@thinkschool.pk");
        var ahmedId    = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");

        var res = await Auth(ahmedToken).GetAsync($"/api/v1/leaves/{ahmedId}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    // ── A01: Employee cannot see the pending queue (manager/HR only) ─────────

    [Fact]
    public async Task Employee_cannot_access_pending_queue()
    {
        var token = await LoginAsync("ahmed.raza@thinkschool.pk");
        var res   = await Auth(token).GetAsync("/api/v1/leaves/pending?status=Submitted");

        // Role check inside the endpoint returns Forbid()
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    // ── A03: Injection — bad inputs return 4xx, never 500 ───────────────────

    [Fact]
    public async Task Malformed_json_body_returns_400_not_500()
    {
        var token = await LoginAsync("ahmed.raza@thinkschool.pk");
        var req   = new HttpRequestMessage(HttpMethod.Post, "/api/v1/leaves")
        {
            Content = new StringContent("{ not valid json !!!", Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await factory.CreateClient().SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Oversized_comment_returns_400_not_500()
    {
        // Sara (Manager) tries to approve with a comment > 500 chars
        var token      = await LoginAsync("sara.khan@thinkschool.pk");
        var longComment = new string('x', 501);

        // Use a non-existent leave ID — the request is rejected by domain before DB lookup matters
        var res = await Auth(token).PatchAsJsonAsync(
            "/api/v1/leaves/00000000-0000-0000-0000-000000000001/manager-approve",
            new { comment = longComment });

        // Either 404 (leave not found) or 400 (domain validation) — never 500
        Assert.True(res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest,
            $"Expected 400 or 404, got {res.StatusCode}");
    }

    // ── A05: Security misconfiguration — all 6 security headers present ──────

    [Theory]
    [InlineData("X-Content-Type-Options")]
    [InlineData("X-Frame-Options")]
    [InlineData("Referrer-Policy")]
    [InlineData("X-Permitted-Cross-Domain-Policies")]
    [InlineData("Cache-Control")]
    [InlineData("Content-Security-Policy")]
    public async Task Security_header_present_on_authenticated_response(string header)
    {
        var token = await LoginAsync("ahmed.raza@thinkschool.pk");
        var ahmedId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
        var res   = await Auth(token).GetAsync($"/api/v1/leaves/{ahmedId}");

        Assert.True(res.Headers.Contains(header) || res.Content.Headers.Contains(header),
            $"Missing security header: {header}");
    }

    // ── A09: Logging / error hygiene — problem details, no stack trace ───────

    [Fact]
    public async Task Error_response_is_problem_details_not_raw_exception()
    {
        var token = await LoginAsync("ahmed.raza@thinkschool.pk");
        // Trigger a domain error (submit with past date)
        var res = await Auth(token).PostAsJsonAsync("/api/v1/leaves",
            new { leaveType = "Annual", fromDate = "2020-01-01", toDate = "2020-01-02" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

        var body = await res.Content.ReadAsStringAsync();
        // Must be a structured problem-details JSON, not a raw stack trace
        Assert.DoesNotContain("at System.", body);
        Assert.DoesNotContain("StackTrace", body);
        Assert.Contains("title", body.ToLower());
    }

    [Fact]
    public async Task Login_failure_does_not_leak_internal_details()
    {
        var res  = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = "nobody@example.com", password = "wrong" });
        var body = await res.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        // Response must not reveal whether the email exists or what the internal error was
        Assert.DoesNotContain("at System.", body);
        Assert.DoesNotContain("exception", body.ToLower());
        Assert.DoesNotContain("stack", body.ToLower());
    }
}
