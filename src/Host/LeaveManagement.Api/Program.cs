using System.IdentityModel.Tokens.Jwt;
using Azure.Identity;
using Microsoft.Extensions.Caching.Memory;
using LeaveManagement.Api;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using LeaveManagement.Leave.Domain;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;
using LeaveManagement.Api.Endpoints;
using LeaveManagement.Api.Middleware;
using LeaveManagement.Approval.Infrastructure;
using LeaveManagement.Leave.Infrastructure;
using LeaveManagement.Notifications.Infrastructure;
using LeaveManagement.Shared.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Azure.Monitor.OpenTelemetry.AspNetCore;

const string DevScheme   = "DevLocal";
const string DevIssuer   = "lms-dev";
const string DevAudience = "lms-dev";

var builder = WebApplication.CreateBuilder(args);

// Key Vault — loads secrets as configuration entries in production/staging.
// Skipped locally when KeyVault:Uri is empty so dev secrets still use dotnet user-secrets.
var keyVaultUri = builder.Configuration["KeyVault:Uri"];
if (!string.IsNullOrEmpty(keyVaultUri))
    builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());

var enableDevAuth = builder.Configuration["ENABLE_DEV_AUTH"] == "true";
var devSecret = enableDevAuth
    ? builder.Configuration["DevAuth:Secret"] ?? "lms-dev-local-testing-secret-key-32ch!!"
    : string.Empty;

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
                IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(devSecret)),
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
        Description  = "Paste a token from /api/auth/login (dev) or az account get-access-token (Entra)"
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

var loginRateLimit = builder.Configuration["DisableRateLimiting"] == "true" ? int.MaxValue : 5;
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(builder.Configuration["Frontend:AllowedOrigin"] ?? "http://localhost:4200")
     .AllowAnyMethod()
     .AllowAnyHeader()));

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("login", o =>
    {
        o.PermitLimit  = loginRateLimit;
        o.Window       = TimeSpan.FromMinutes(1);
        o.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        o.QueueLimit   = 0;
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<LeaveCacheInvalidator>();
builder.Services.AddHealthChecks()
    .AddCheck<LeaveManagement.Api.Health.SqlHealthCheck>("sql-server",    tags: ["db"])
    .AddCheck<LeaveManagement.Api.Health.ServiceBusHealthCheck>("service-bus", tags: ["messaging"]);

var app = builder.Build();

// Apply schema / migrations and seed demo data before accepting traffic
{
    using var scope = app.Services.CreateScope();
    var sp = scope.ServiceProvider;

    var leaveDb  = sp.GetRequiredService<LeaveManagement.Leave.Infrastructure.Persistence.LeaveDbContext>();
    var isSqlite = leaveDb.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;

    if (isSqlite)
    {
        // Tests wire SQLite — EnsureCreated is correct here (no migration history needed)
        await leaveDb.Database.EnsureCreatedAsync();
        await sp.GetRequiredService<SharedDbContext>().Database.EnsureCreatedAsync();
        await sp.GetRequiredService<LeaveManagement.Approval.Infrastructure.Persistence.ApprovalDbContext>().Database.EnsureCreatedAsync();
        await sp.GetRequiredService<LeaveManagement.Notifications.Infrastructure.Persistence.NotificationsDbContext>().Database.EnsureCreatedAsync();
    }
    else
    {
        await leaveDb.Database.MigrateAsync();
        await sp.GetRequiredService<SharedDbContext>().Database.MigrateAsync();
        await sp.GetRequiredService<LeaveManagement.Approval.Infrastructure.Persistence.ApprovalDbContext>().Database.MigrateAsync();
        await sp.GetRequiredService<LeaveManagement.Notifications.Infrastructure.Persistence.NotificationsDbContext>().Database.MigrateAsync();
    }

    // Seed demo users and leave balances — only when dev auth is enabled, idempotent
    if (enableDevAuth)
    {
        var db = leaveDb;

        // Org hierarchy (Director → Sr Managers → Engineers / HR)
        // samiId is the real Entra ID OID — lets Sami sign in via Microsoft and have full manager capabilities
        var zaraId  = Guid.Parse("a0000000-0000-0000-0000-000000000004");
        var saraId  = Guid.Parse("a0000000-0000-0000-0000-000000000001");
        var aliId   = Guid.Parse("a0000000-0000-0000-0000-000000000003");
        var ahmedId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
        var usmanId = Guid.Parse("a0000000-0000-0000-0000-000000000002");
        var samiId  = Guid.Parse("e62f14f1-89bf-4b1c-b9da-b112de547b90"); // Entra ID OID
        var ayaId   = Guid.Parse("b0000000-0000-0000-0000-000000000007");

        var seedEmployees = new[]
        {
            new Employee { Id = zaraId,  Email = "zara.ahmed@thinkschool.com",       PasswordHash = PasswordHasher.Hash("ThinkSchool@123"), Name = "Zara Ahmed",         Role = "Manager",  Department = "Executive",    ManagerId = null,   Gender = "Female" },
            new Employee { Id = saraId,  Email = "sara.khan@thinkschool.com",        PasswordHash = PasswordHasher.Hash("ThinkSchool@123"), Name = "Sara Khan",          Role = "Manager",  Department = "Engineering",  ManagerId = zaraId, Gender = "Female" },
            new Employee { Id = samiId,  Email = "samiahmmed.khatib@colostate.edu",  PasswordHash = PasswordHasher.Hash("ThinkSchool@123"), Name = "Sami Ahmmed Khatib", Role = "Manager",  Department = "Engineering",  ManagerId = saraId, Gender = "Male"   },
            new Employee { Id = aliId,   Email = "ali.hassan@thinkschool.com",       PasswordHash = PasswordHasher.Hash("ThinkSchool@123"), Name = "Ali Hassan",         Role = "Manager",  Department = "Engineering",  ManagerId = saraId, Gender = "Male"   },
            new Employee { Id = ahmedId, Email = "ahmed.raza@thinkschool.com",       PasswordHash = PasswordHasher.Hash("ThinkSchool@123"), Name = "Ahmed Raza",         Role = "Employee", Department = "Engineering",  ManagerId = samiId, Gender = "Male"   },
            new Employee { Id = ayaId,   Email = "aya.malik@thinkschool.com",        PasswordHash = PasswordHasher.Hash("ThinkSchool@123"), Name = "Aya Malik",          Role = "Employee", Department = "Engineering",  ManagerId = aliId,  Gender = "Female" },
            new Employee { Id = usmanId, Email = "usman.ali@thinkschool.com",        PasswordHash = PasswordHasher.Hash("ThinkSchool@123"), Name = "Usman Ali",          Role = "HR",       Department = "HR",           ManagerId = zaraId, Gender = "Male"   },
        };

        var existingIds = db.Employees.Select(e => e.Id).ToHashSet();
        foreach (var emp in seedEmployees)
        {
            if (!existingIds.Contains(emp.Id))
                db.Employees.Add(emp);
            else
                db.Database.ExecuteSqlRaw(
                    "UPDATE employees SET Gender = {0} WHERE Id = {1}", emp.Gender, emp.Id);
        }

        var allIds = seedEmployees.Select(e => e.Id).ToArray();
        var leaveTypes = new[]
        {
            (LeaveType.Annual,    30),
            (LeaveType.Sick,      15),
            (LeaveType.Casual,    10),
            (LeaveType.Maternity, 90),
            (LeaveType.Paternity,  7),
        };
        foreach (var empId in allIds)
        {
            var existing = db.LeaveBalances.Where(b => b.EmployeeId == empId).Select(b => b.LeaveType).ToHashSet();
            foreach (var (type, days) in leaveTypes)
                if (!existing.Contains(type))
                    db.LeaveBalances.Add(new LeaveBalance(empId, type, days));
        }

        await db.SaveChangesAsync();
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Leave Management API v1"));
}

// Security headers — fix common ZAP findings
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    ctx.Response.Headers.Append("X-Frame-Options", "DENY");
    ctx.Response.Headers.Append("Referrer-Policy", "no-referrer");
    ctx.Response.Headers.Append("X-Permitted-Cross-Domain-Policies", "none");
    ctx.Response.Headers.Append("Cache-Control", "no-store");
    ctx.Response.Headers.Append("Content-Security-Policy", "default-src 'none'; frame-ancestors 'none'");
    await next();
});

app.UseExceptionHandler();
app.UseCors();
app.UseRateLimiter();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapLeaveEndpoints();

// Employee directory — reads from DB so names and roles are always in sync
app.MapGet("/api/v1/employees", async (LeaveManagement.Leave.Infrastructure.Persistence.LeaveDbContext db, IMemoryCache cache) =>
{
    if (!cache.TryGetValue("employees", out object? cached))
    {
        var employees = await db.Employees.OrderBy(e => e.Name).ToListAsync();
        cached = employees.Select(e => new { id = e.Id.ToString(), e.Name, e.Role, e.ManagerId, e.Gender }).ToList();
        cache.Set("employees", cached, TimeSpan.FromMinutes(5));
    }
    return Results.Ok(cached);
}).RequireAuthorization("AnyAppUser");

app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = async (ctx, report) =>
    {
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsJsonAsync(new
        {
            status     = report.Status.ToString(),
            durationMs = report.TotalDuration.TotalMilliseconds,
            checks     = report.Entries.Select(e => new
            {
                name        = e.Key,
                status      = e.Value.Status.ToString(),
                description = e.Value.Description,
                durationMs  = e.Value.Duration.TotalMilliseconds,
                error       = e.Value.Exception?.Message
            })
        }, ctx.RequestAborted);
    }
}).AllowAnonymous();

if (enableDevAuth)
    app.MapAuthEndpoints(DevIssuer, DevAudience, devSecret);

app.Run();

// Needed for WebApplicationFactory<Program> in API integration tests
public partial class Program { }
