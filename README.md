# LeaveManagement System

A full-stack leave management application built with **.NET 10** and **Angular 21**, following clean architecture, CQRS, and event-driven patterns.

---

## Tech Stack

| Layer | Technology |
|---|---|
| Backend API | .NET 10 Minimal APIs |
| Architecture | Clean Architecture + CQRS (MediatR) |
| ORM | Entity Framework Core 9 |
| Database | SQLite (dev) |
| Messaging | Azure Service Bus (outbox relay) |
| Observability | OpenTelemetry + Serilog |
| Frontend | Angular 21 (standalone components, signals) |
| UI Library | Angular Material 18 |
| Auth | JWT Bearer — dev login + real token flow |

---

## Features

- **Employee** — submit, withdraw, and cancel leave requests with real-time balance tracking
- **Manager** — approve or reject submitted requests from a live queue
- **HR** — final approval gate, full visibility across all employees
- **Leave types** — Annual, Sick, Casual, Unpaid, Maternity (90 days), Paternity (7 days)
- **Business rules** — 3-day advance notice for Annual/Unpaid, Casual capped at 3 days, weekend start/end blocked
- **Notifications** — outbox pattern publishes domain events to Azure Service Bus topics
- **Token lifecycle** — session expiry warning banner + auto-logout

---

## Project Structure

```
LeaveManagement/
├── src/
│   ├── Core/
│   │   ├── LeaveManagement.Domain/        # Entities, domain events, value objects
│   │   └── LeaveManagement.Application/   # CQRS commands/queries, validators
│   ├── Infrastructure/
│   │   ├── LeaveManagement.Persistence/   # EF Core DbContext, repositories
│   │   └── LeaveManagement.Infrastructure/ # Service Bus, outbox relay, email
│   └── Host/
│       └── LeaveManagement.Api/           # Minimal API endpoints, middleware
└── lms-ui/                                # Angular 21 frontend
    └── src/app/
        ├── core/                          # Auth, leave, employee, toast services
        ├── features/                      # Dashboard, Leaves, Balances, Approvals
        └── shared/                        # Skeleton loader, shared components
```

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org)
- Angular CLI 21: `npm install -g @angular/cli`

### Backend

```bash
cd src/Host/LeaveManagement.Api
dotnet run
# API available at https://localhost:5001
```

On first run the SQLite database is created automatically via EF Core migrations.

Seed dev data (employees + leave balances):

```bash
# Seed employees and leave balances
curl -X POST https://localhost:5001/api/dev/seed
```

### Frontend

```bash
cd lms-ui
npm install
ng serve
# App available at http://localhost:4200
```

The Angular dev server proxies all `/api` requests to `https://localhost:5001` via `proxy.conf.json`.

---

## Dev Login Credentials

| Role | Email | Password |
|---|---|---|
| Employee | ahmed.raza@thinkschool.pk | ThinkSchool@123 |
| Manager | sara.khan@thinkschool.pk | ThinkSchool@123 |
| HR | usman.ali@thinkschool.pk | ThinkSchool@123 |

---

## API Overview

| Method | Endpoint | Description |
|---|---|---|
| `POST` | `/api/v1/leaves` | Submit a leave request |
| `GET` | `/api/v1/leaves/my` | List my leave requests |
| `PATCH` | `/api/v1/leaves/{id}/withdraw` | Withdraw a pending request |
| `PATCH` | `/api/v1/leaves/{id}/cancel` | Cancel an approved request |
| `GET` | `/api/v1/leaves/pending/manager` | Manager approval queue |
| `GET` | `/api/v1/leaves/pending/hr` | HR approval queue |
| `POST` | `/api/v1/leaves/{id}/manager-approve` | Manager approve |
| `POST` | `/api/v1/leaves/{id}/manager-reject` | Manager reject |
| `POST` | `/api/v1/leaves/{id}/hr-approve` | HR approve |
| `POST` | `/api/v1/leaves/{id}/hr-reject` | HR reject |
| `GET` | `/api/v1/balances/my` | My leave balances |
| `GET` | `/api/v1/employees` | Employee directory |

All endpoints require `Authorization: Bearer <token>` except the dev token endpoint.

---

## Architecture Highlights

**CQRS with MediatR** — every use case is a discrete command or query handler. The API layer is thin; all business logic lives in the Application layer.

**Outbox pattern** — domain events (e.g. `LeaveApproved`) are persisted in the same transaction as the aggregate change and then relayed to Azure Service Bus by a background `OutboxRelay` hosted service. This guarantees at-least-once delivery.

**Clean Architecture** — the Domain layer has zero infrastructure dependencies. EF Core and Service Bus implementations are in the Infrastructure layer and injected via interfaces.

**Angular Signals** — the frontend uses Angular 21's signal-based reactivity (`signal()`, `computed()`, `effect()`) throughout, with no NgRx or BehaviorSubject.

---

## Running Tests

```bash
# Backend unit + integration tests
dotnet test

# Frontend
cd lms-ui && ng test
```
