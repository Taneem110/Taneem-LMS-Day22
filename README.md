# LeaveMS — Leave Management System

A full-stack leave management portal built with **.NET 10** and **Angular 21**, following clean architecture, CQRS, and event-driven patterns. Deployed on **Azure Container Apps** (API) and **Azure Static Web Apps** (frontend).

---

## Live URLs

| | URL |
|---|---|
| **Frontend** | https://brave-sky-0e711580f.7.azurestaticapps.net/login |
| **Backend API** | https://lms-dev-api.bluestone-ca3d52ab.eastus.azurecontainerapps.io |
| **Swagger** | https://lms-dev-api.bluestone-ca3d52ab.eastus.azurecontainerapps.io/swagger |
| **Health Check** | https://lms-dev-api.bluestone-ca3d52ab.eastus.azurecontainerapps.io/health |

---

## Tech Stack

| Layer | Technology |
|---|---|
| Backend API | .NET 10 Minimal APIs |
| Architecture | Clean Architecture + CQRS (no MediatR — direct handler injection) |
| ORM | Entity Framework Core 10 |
| Database | SQL Server (production) · SQLite (local dev) |
| Caching | `IMemoryCache` with `CancellationChangeToken` invalidation |
| Messaging | Azure Service Bus (outbox relay) |
| Observability | OpenTelemetry + Azure Monitor |
| Auth | JWT Bearer — dev tokens + Azure Entra ID |
| Rate Limiting | ASP.NET Core fixed-window rate limiter |
| Frontend | Angular 21 (standalone components, signals) |
| UI Library | Angular Material |
| Hosting | Azure Container Apps (API) · Azure Static Web Apps (UI) |

---

## Features

- **Employee** — submit, withdraw and cancel leave requests; real-time balance tracking
- **Manager** — approve or reject submitted requests from a live pending queue
- **HR** — final approval gate; full visibility across all employees
- **Leave types** — Annual (30d), Sick (15d), Casual (10d), Unpaid, Maternity (90d), Paternity (7d)
- **Business rules** — 3-day advance notice for Annual/Unpaid · Casual capped at 3 days · weekends blocked · past dates blocked · overlap detection · balance check
- **Caching** — read endpoints cached with 30–60 s TTL; all mutations invalidate the cache atomically via `LeaveCacheInvalidator`
- **In-app notifications** — managers notified on new submissions; HR notified on manager approval; persisted to `localStorage` per user
- **Outbox pattern** — domain events published to Azure Service Bus with at-least-once delivery guarantee
- **Token lifecycle** — session expiry banner + auto-logout
- **Security** — OWASP headers, rate limiting on login, 1 MB body cap, no `Server` header

---

## Project Structure

```
LeaveManagement/
├── src/
│   ├── Host/
│   │   └── LeaveManagement.Api/           # Minimal API host, middleware, seeding
│   └── Modules/
│       ├── Leave/
│       │   ├── LeaveManagement.Leave.Domain/         # Entities, domain events, business rules
│       │   ├── LeaveManagement.Leave.Application/    # CQRS command/query handlers
│       │   └── LeaveManagement.Leave.Infrastructure/ # EF Core, repositories
│       ├── Approval/
│       │   └── LeaveManagement.Approval.Infrastructure/
│       ├── Notifications/
│       │   └── LeaveManagement.Notifications.Infrastructure/
│       └── Shared/
│           └── LeaveManagement.Shared.Infrastructure/ # Outbox, Service Bus relay
├── tests/
│   ├── LeaveManagement.Tests.Unit/        # Domain logic tests
│   ├── LeaveManagement.Tests.Integration/ # EF Core / repository tests (SQLite in-memory)
│   └── LeaveManagement.Tests.Api/        # End-to-end API tests (WebApplicationFactory)
└── lms-ui/                               # Angular 21 frontend
    └── src/app/
        ├── core/                         # Auth, leave, employee, notification, toast services
        ├── features/                     # Dashboard, Leaves, Balances, Approvals, HR
        └── shared/                       # Skeleton loader, layout components
```

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org)
- Angular CLI: `npm install -g @angular/cli`

### Backend

```bash
cd src/Host/LeaveManagement.Api
dotnet run
# API at https://localhost:5001
# Swagger at https://localhost:5001/swagger
```

On first run the SQLite database is created automatically and seeded with demo employees and leave balances. No manual migration step required.

### Frontend

```bash
cd lms-ui
npm install
ng serve
# App at http://localhost:4200
```

The Angular dev server proxies all `/api` requests to `https://localhost:5001` via `proxy.conf.json`.

---

## Demo Accounts

> All demo accounts, their roles, and the full org hierarchy (who reports to whom) are displayed directly on the **login page** of the app. Click any row to auto-fill the credentials — no copy-pasting needed.

All accounts use password **`ThinkSchool@123`**

| Name | Email | Role |
|---|---|---|
| Zara Ahmed | zara.ahmed@thinkschool.pk | Manager (Director — no manager above) |
| Sara Khan | sara.khan@thinkschool.pk | Manager |
| Ali Hassan | ali.hassan@thinkschool.pk | Manager |
| Ahmed Raza | ahmed.raza@thinkschool.pk | Employee |
| Usman Ali | usman.ali@thinkschool.pk | HR |

---

## API Overview

| Method | Endpoint | Auth | Description |
|---|---|---|---|
| `POST` | `/api/auth/login` | Public | Get a dev JWT token |
| `POST` | `/api/v1/leaves` | Employee | Submit a leave request |
| `GET` | `/api/v1/leaves/{employeeId}` | Employee/Manager/HR | List leaves for employee |
| `GET` | `/api/v1/leaves/{employeeId}/balance` | Employee/Manager/HR | Leave balances |
| `GET` | `/api/v1/leaves/pending?status=Submitted` | Manager/HR | Pending approval queue |
| `GET` | `/api/v1/leaves/all` | Manager/HR | All leaves (paginated) |
| `PATCH` | `/api/v1/leaves/{id}/withdraw` | Employee | Withdraw a pending request |
| `PATCH` | `/api/v1/leaves/{id}/cancel` | Employee | Cancel an approved request |
| `PATCH` | `/api/v1/leaves/{id}/manager-approve` | Manager | Manager approval |
| `PATCH` | `/api/v1/leaves/{id}/manager-reject` | Manager | Manager rejection |
| `PATCH` | `/api/v1/leaves/{id}/hr-approve` | HR | HR final approval |
| `PATCH` | `/api/v1/leaves/{id}/hr-reject` | HR | HR rejection |
| `GET` | `/api/v1/employees` | Any | Employee directory |
| `GET` | `/health` | Public | Health check |

All protected endpoints require `Authorization: Bearer <token>`.

---

## Approval & Rejection Flow

### Leave Status State Machine

```
                        ┌─────────────┐
                        │  Submitted  │──────────────────────────┐
                        └──────┬──────┘                          │
                               │                                  │ Employee withdraws
               ┌───────────────┼───────────────┐                 │
               │ Manager       │               │ Manager          ▼
               │ approves      │               │ rejects    ┌───────────┐
               ▼               │               ▼            │ Withdrawn │
      ┌─────────────────┐      │     ┌──────────────────┐   └───────────┘
      │ ManagerApproved │      │     │ ManagerRejected  │
      └────────┬────────┘      │     └──────────────────┘
               │               │
               │               │ Employee withdraws
    ┌──────────┼──────────┐    │
    │ HR       │          │ HR └──────────────────────────► Withdrawn
    │ approves │          │ rejects
    ▼          │          ▼
┌────────────┐ │  ┌─────────────┐
│ HrApproved │ │  │  HrRejected │
└─────┬──────┘ │  └─────────────┘
      │        │
      │ Employee cancels (before leave starts)
      ▼
┌───────────┐
│ Cancelled │
└───────────┘
```

---

### Step-by-Step Flow

#### Step 1 — Employee Submits a Request

The employee fills in the leave type, start date, and end date and clicks **Submit**.

**Frontend validations (before API call):**
- Both dates are required
- End date must be on or after start date
- Dates are enforced in the calendar picker (no weekends, 3-day notice for Annual/Unpaid)
- Casual cannot exceed 3 working days; Paternity 7 calendar days; Maternity 90 calendar days

**Backend validations (domain layer):**
- Leave cannot start in the past
- Annual and Unpaid require at least 3 working days advance notice
- Leave cannot start or end on a weekend (except Maternity/Paternity)
- A single request cannot span more than 30 calendar days (except Maternity/Paternity)
- No overlapping leave request can already exist for the same period
- No active leave of the same type can already be pending
- Employee must have sufficient leave balance (Unpaid is exempt)

On success the request is saved with status **`Submitted`** and a `LeaveSubmitted` domain event is published to the outbox.

> **Special case — Director with no manager:** If the employee has no `DesignatedManagerId` (e.g. Zara Ahmed), the manager approval stage is skipped automatically and the request jumps straight to **`ManagerApproved`**, waiting only for HR.

---

#### Step 2 — Manager Reviews the Request

The designated manager logs in and opens **Approvals → Pending Requests**. They see only the requests from their direct reports.

**Approve**
- Manager clicks **Approve** and optionally adds a comment
- Status moves to **`ManagerApproved`**
- A `ManagerApproved` domain event is raised and relayed to Azure Service Bus
- HR is notified in-app that a request is awaiting their review
- The request disappears from the manager queue and appears in the HR queue

**Reject**
- Manager clicks **Reject** and must provide a rejection reason (required)
- Status moves to **`ManagerRejected``**
- The rejection reason is stored on the request and shown to the employee
- Leave balance is **not** deducted

**Guard rules enforced on the backend:**
- A manager cannot approve or reject their own leave request
- Only the designated manager (the employee's direct line manager) can action the request — any other manager gets a 403

---

#### Step 3 — HR Reviews the Manager-Approved Request

HR logs in and opens **Approvals → HR Queue**. They see all `ManagerApproved` requests across the organisation.

**Approve**
- HR clicks **Approve** with an optional comment
- Status moves to **`HrApproved`**
- The leave balance is **deducted** at this point (working days for most types; calendar days for Maternity/Paternity)
- A `HrApproved` domain event is raised
- The employee sees the request as **Approved** in their leave list

**Reject**
- HR clicks **Reject** with a mandatory reason
- Status moves to **`HrRejected`**
- Leave balance is **not** deducted
- The rejection reason is visible to the employee

---

#### Step 4 — Employee Post-Approval Actions

| Action | When allowed | Effect |
|---|---|---|
| **Withdraw** | Status is `Submitted` or `ManagerApproved` | Status → `Withdrawn`; no balance change |
| **Cancel** | Status is `HrApproved` and cancellation date is before leave start | Status → `Cancelled`; balance **restored** |

---

### Domain Events Published

Every state transition raises a domain event that is persisted in the outbox and relayed to Azure Service Bus:

| Event | Trigger |
|---|---|
| `LeaveSubmitted` | Employee submits a request |
| `ManagerApproved` | Manager approves |
| `ManagerRejected` | Manager rejects |
| `HrApproved` | HR approves (balance deducted) |
| `HrRejected` | HR rejects |
| `LeaveWithdrawn` | Employee withdraws |
| `LeaveCancelled` | Employee cancels an approved request |

---

### Org Hierarchy and Approval Routing

```
Zara Ahmed  (Manager / Director)  ← no manager above; her requests auto-skip manager stage
    │
    ├── Sara Khan  (Manager)       ← Zara is Sara's designated approver
    │       │
    │       ├── Ali Hassan  (Manager)   ← Sara is Ali's designated approver
    │       │
    │       └── Ahmed Raza  (Employee)  ← Sara is Ahmed's designated approver
    │
    └── Usman Ali  (HR)            ← Zara is Usman's designated approver
```

When an employee submits a request, the `DesignatedManagerId` is resolved from their `ManagerId` field and stamped onto the leave request at submission time. This means manager reassignments after submission do not affect in-flight requests.

---

## Architecture Highlights

**CQRS without MediatR** — each use case is a discrete command or query handler registered directly in DI. The API layer is thin; all business logic lives in the Application and Domain layers.

**Modular monolith** — Leave, Approval, and Notifications are separate modules with their own DbContext and application layer. They share infrastructure only through the outbox.

**Outbox pattern** — domain events (e.g. `LeaveSubmitted`, `ManagerApproved`) are persisted in the same DB transaction as the aggregate and relayed to Azure Service Bus by a background `OutboxRelay` hosted service, guaranteeing at-least-once delivery.

**Cache invalidation** — `LeaveCacheInvalidator` (singleton) holds a `CancellationTokenSource`. All read cache entries register `GetChangeToken()`. Any mutation calls `Invalidate()`, which cancels the token and atomically evicts all cached entries.

**Angular Signals** — the frontend uses Angular 21's signal-based reactivity (`signal()`, `computed()`) throughout, with no NgRx or RxJS `BehaviorSubject`.

---

## Running Tests

```bash
# All tests (unit + integration + API)
dotnet test

# With coverage
dotnet test --collect:"XPlat Code Coverage"
```

83 tests total — 27 unit, 22 integration, 34 API (end-to-end via `WebApplicationFactory`).
