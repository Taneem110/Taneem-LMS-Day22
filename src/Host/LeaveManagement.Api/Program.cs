using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using LeaveManagement.Api.Endpoints;
using LeaveManagement.Api.Middleware;
using LeaveManagement.Approval.Infrastructure;
using LeaveManagement.Leave.Infrastructure;
using LeaveManagement.Notifications.Infrastructure;
using LeaveManagement.Shared.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Azure.Monitor.OpenTelemetry.AspNetCore;

const string DevScheme   = "DevLocal";
const string DevIssuer   = "lms-dev";
const string DevAudience = "lms-dev";
const string DevSecret   = "lms-dev-local-testing-secret-key-32ch!!";

var builder = WebApplication.CreateBuilder(args);

var enableDevAuth = builder.Configuration["ENABLE_DEV_AUTH"] == "true";

// Limit request body to 1 MB and remove the Server header to avoid info leakage
builder.WebHost.ConfigureKestrel(o =>
{
    o.Limits.MaxRequestBodySize = 1 * 1024 * 1024;
    o.AddServerHeader = false;
});

if (!string.IsNullOrEmpty(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
    builder.Services.AddOpenTelemetry()
        .UseAzureMonitor()
        .WithTracing(t => t.AddSource("LeaveManagement.OutboxRelay"));

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

if (enableDevAuth)
{
    // Dual scheme: Entra ID for real users, DevLocal for test tokens.
    // A policy scheme inspects the JWT issuer and routes accordingly.
    builder.Services
        .AddAuthentication(o =>
        {
            o.DefaultAuthenticateScheme = "smart";
            o.DefaultChallengeScheme    = "smart";
        })
        .AddPolicyScheme("smart", "smart", o =>
            o.ForwardDefaultSelector = ctx =>
            {
                var auth = ctx.Request.Headers.Authorization.FirstOrDefault();
                if (auth?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true)
                {
                    try
                    {
                        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(auth[7..]);
                        if (jwt.Issuer == DevIssuer) return DevScheme;
                    }
                    catch { }
                }
                return JwtBearerDefaults.AuthenticationScheme;
            })
        .AddMicrosoftIdentityWebApi(builder.Configuration);

    builder.Services
        .AddAuthentication()
        .AddJwtBearer(DevScheme, o =>
        {
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer              = DevIssuer,
                ValidAudience            = DevAudience,
                IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(DevSecret)),
                ValidateIssuerSigningKey = true,
                ValidateLifetime         = true,
                RoleClaimType            = ClaimTypes.Role,
            };
        });
}
else
{
    builder.Services.AddMicrosoftIdentityWebApiAuthentication(builder.Configuration);
}

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AnyAppUser",  p => p.RequireRole("Employee", "Manager", "HR"))
    .AddPolicy("ManagerOnly", p => p.RequireRole("Manager"))
    .AddPolicy("HrOnly",      p => p.RequireRole("HR"));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Leave Management API", Version = "v1" });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type         = SecuritySchemeType.Http,
        Scheme       = "bearer",
        BearerFormat = "JWT",
        Description  = "Paste a token from /api/dev/token (dev) or az account get-access-token (Entra)"
    });
    options.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
    {
        { new OpenApiSecuritySchemeReference("Bearer"), new List<string>() }
    });
});
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddLeaveModule(builder.Configuration);
builder.Services.AddApprovalModule(builder.Configuration);
builder.Services.AddNotificationsModule(builder.Configuration);
builder.Services.AddSharedInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Leave Management API v1"));

// Security headers — fix common ZAP findings
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    ctx.Response.Headers.Append("X-Frame-Options", "DENY");
    ctx.Response.Headers.Append("Referrer-Policy", "no-referrer");
    ctx.Response.Headers.Append("X-Permitted-Cross-Domain-Policies", "none");
    ctx.Response.Headers.Append("Cache-Control", "no-store");
    await next();
});

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapLeaveEndpoints();

app.MapPost("/api/seed", async ([FromQuery] Guid? employeeId, LeaveManagement.Leave.Infrastructure.Persistence.LeaveDbContext db) =>
{
    var id = employeeId ?? Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
    db.LeaveBalances.Add(new LeaveManagement.Leave.Domain.LeaveBalance(id, LeaveManagement.Leave.Domain.LeaveType.Annual, 20));
    db.LeaveBalances.Add(new LeaveManagement.Leave.Domain.LeaveBalance(id, LeaveManagement.Leave.Domain.LeaveType.Sick, 10));
    db.LeaveBalances.Add(new LeaveManagement.Leave.Domain.LeaveBalance(id, LeaveManagement.Leave.Domain.LeaveType.Casual, 10));
    db.LeaveBalances.Add(new LeaveManagement.Leave.Domain.LeaveBalance(id, LeaveManagement.Leave.Domain.LeaveType.Maternity, 90));
    db.LeaveBalances.Add(new LeaveManagement.Leave.Domain.LeaveBalance(id, LeaveManagement.Leave.Domain.LeaveType.Paternity, 7));
    await db.SaveChangesAsync();
    return Results.Ok($"Seeded for {id}");
});

if (enableDevAuth)
{
    app.MapPost("/api/dev/token", ([FromQuery] string role, [FromQuery] Guid userId) =>
    {
        string[] validRoles = ["Employee", "Manager", "HR"];
        if (!validRoles.Contains(role))
            return Results.BadRequest($"Invalid role. Valid values: {string.Join(", ", validRoles)}");

        var claims = new[]
        {
            new Claim("oid", userId.ToString()),
            new Claim(ClaimTypes.Role, role),
        };
        var key   = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(DevSecret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer:             DevIssuer,
            audience:           DevAudience,
            claims:             claims,
            expires:            DateTime.UtcNow.AddHours(8),
            signingCredentials: creds);
        return Results.Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token) });
    }).AllowAnonymous();
}

app.Run();
