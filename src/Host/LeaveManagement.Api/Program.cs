using LeaveManagement.Api.Endpoints;
using LeaveManagement.Approval.Infrastructure;
using LeaveManagement.Leave.Infrastructure;
using LeaveManagement.Notifications.Infrastructure;
using LeaveManagement.Shared.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddLeaveModule(builder.Configuration);
builder.Services.AddApprovalModule(builder.Configuration);
builder.Services.AddNotificationsModule(builder.Configuration);
builder.Services.AddSharedInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseHttpsRedirection();
app.MapLeaveEndpoints();
app.Run();
