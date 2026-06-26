using System.Net;
using System.Net.Http.Json;

namespace LeaveManagement.Tests.Api;

public class AuthTests(ApiWebApplicationFactory factory) : IClassFixture<ApiWebApplicationFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Login_with_valid_credentials_returns_200_and_token()
    {
        var res = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = "ahmed.raza@thinkschool.pk", password = "ThinkSchool@123" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(body?.Token);
        Assert.True(body.Token.Split('.').Length == 3, "expected a 3-part JWT");
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var res = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = "ahmed.raza@thinkschool.pk", password = "WrongPassword" });

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Login_with_unknown_email_returns_401()
    {
        var res = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = "nobody@thinkschool.pk", password = "ThinkSchool@123" });

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Protected_endpoint_without_token_returns_401()
    {
        var res = await _client.GetAsync(
            $"/api/v1/leaves/{Guid.NewGuid()}?status=Submitted");

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Security_headers_present_on_every_response()
    {
        var res = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = "ahmed.raza@thinkschool.pk", password = "ThinkSchool@123" });

        Assert.True(res.Headers.Contains("X-Content-Type-Options"));
        Assert.True(res.Headers.Contains("X-Frame-Options"));
        Assert.True(res.Headers.Contains("Referrer-Policy"));
        Assert.True(res.Headers.Contains("Content-Security-Policy"));
    }

    private record TokenResponse(string Token);
}
