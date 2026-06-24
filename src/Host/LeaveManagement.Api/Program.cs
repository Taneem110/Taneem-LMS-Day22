using System.Text.Json.Serialization;
using LeaveManagement.Api.Endpoints;
using LeaveManagement.Api.Middleware;
using LeaveManagement.Approval.Infrastructure;
using LeaveManagement.Leave.Infrastructure;
using LeaveManagement.Notifications.Infrastructure;
using LeaveManagement.Shared.Infrastructure;
using Microsoft.Identity.Web;
using Microsoft.OpenApi;
using Azure.Monitor.OpenTelemetry.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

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

builder.Services.AddMicrosoftIdentityWebApiAuthentication(builder.Configuration);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AnyAppUser",  p => p.RequireRole("Employee", "Manager", "HR"))
    .AddPolicy("ManagerOnly", p => p.RequireRole("Manager"))
    .AddPolicy("HrOnly",      p => p.RequireRole("HR"));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Leave Management API", Version = "v1" });

    var tenantId  = builder.Configuration["AzureAd:TenantId"];
    var clientId  = builder.Configuration["AzureAd:ClientId"];
    var authority = $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0";

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type        = SecuritySchemeType.Http,
        Scheme      = "bearer",
        BearerFormat = "JWT",
        Description = "Paste your Bearer token from: az account get-access-token --resource api://b06dc813-a1b9-4b52-b318-b409cb27dc3f"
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
    await next();
});

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapLeaveEndpoints();

app.MapPost("/api/seed", async ([Microsoft.AspNetCore.Mvc.FromQuery] Guid? employeeId, LeaveManagement.Leave.Infrastructure.Persistence.LeaveDbContext db) =>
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

app.Run();
