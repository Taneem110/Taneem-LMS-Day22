FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY LeaveManagement.slnx .
COPY src/Host/LeaveManagement.Api/*.csproj                                              src/Host/LeaveManagement.Api/
COPY src/Modules/Leave/LeaveManagement.Leave.Domain/*.csproj                            src/Modules/Leave/LeaveManagement.Leave.Domain/
COPY src/Modules/Leave/LeaveManagement.Leave.Application/*.csproj                       src/Modules/Leave/LeaveManagement.Leave.Application/
COPY src/Modules/Leave/LeaveManagement.Leave.Infrastructure/*.csproj                    src/Modules/Leave/LeaveManagement.Leave.Infrastructure/
COPY src/Modules/Approval/LeaveManagement.Approval.Domain/*.csproj                      src/Modules/Approval/LeaveManagement.Approval.Domain/
COPY src/Modules/Approval/LeaveManagement.Approval.Application/*.csproj                 src/Modules/Approval/LeaveManagement.Approval.Application/
COPY src/Modules/Approval/LeaveManagement.Approval.Infrastructure/*.csproj              src/Modules/Approval/LeaveManagement.Approval.Infrastructure/
COPY src/Modules/Notifications/LeaveManagement.Notifications.Domain/*.csproj            src/Modules/Notifications/LeaveManagement.Notifications.Domain/
COPY src/Modules/Notifications/LeaveManagement.Notifications.Application/*.csproj       src/Modules/Notifications/LeaveManagement.Notifications.Application/
COPY src/Modules/Notifications/LeaveManagement.Notifications.Infrastructure/*.csproj    src/Modules/Notifications/LeaveManagement.Notifications.Infrastructure/
COPY src/Shared/LeaveManagement.Shared.Domain/*.csproj                                  src/Shared/LeaveManagement.Shared.Domain/
COPY src/Shared/LeaveManagement.Shared.Infrastructure/*.csproj                          src/Shared/LeaveManagement.Shared.Infrastructure/

RUN dotnet restore src/Host/LeaveManagement.Api/LeaveManagement.Api.csproj

COPY src/ src/
RUN dotnet publish src/Host/LeaveManagement.Api/LeaveManagement.Api.csproj \
    -c Release \
    --no-restore \
    -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "LeaveManagement.Api.dll"]
