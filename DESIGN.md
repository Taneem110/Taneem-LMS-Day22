# Leave Management System — Day 22 Capstone Design

## What I Built and Why

I picked Leave Management because every company needs it. The idea is simple — employee applies for leave, manager approves, HR gives final sign-off, and the balance gets deducted. If the employee cancels before the leave starts, the balance comes back.

I built this as a modular monolith. One app, but each module (Leave, Approval, Notifications) is completely self-contained. It has its own domain, its own application layer, and its own infrastructure. They don't share code with each other — they only talk through events.

---

## Bounded Contexts

### Leave (core)
This is where everything important happens. It owns the leave request and the employee's leave balance.

Owns: LeaveRequest, LeaveBalance, LeaveType, LeaveStatus

- Takes in leave applications
- Checks dates and balance before submitting
- Tracks the full lifecycle of each request
- Deducts balance on HR approval, restores it on cancel or withdraw

### Approval
Just records who approved or rejected what and when. Full audit trail.

Owns: ApprovalStep

- Listens for events from Leave module
- Writes its own approval records
- Never touches Leave tables directly

### Notifications
Only sends messages. Doesn't touch Leave or Approval data.

Owns: LeaveAlert

- Notifies manager when a new request comes in
- Updates employee at each stage
- Sends reminders the day before leave starts

---

## Core Aggregate — LeaveRequest

LeaveRequest is the main object. It enforces all the business rules and won't let you do things in the wrong order.

State machine:

```
Submitted → ManagerApproved → HrApproved
          ↘ ManagerRejected
                            ↘ HrRejected
Submitted or ManagerApproved → Withdrawn
HrApproved → Cancelled (only before leave starts)
```

Methods:

**Submit** — checks dates aren't in the past, end is after start, employee has enough balance. Raises LeaveSubmitted.

**ApproveByManager** — only allowed from Submitted. Raises ManagerApproved.

**RejectByManager** — only from Submitted, reason can't be empty. Raises ManagerRejected.

**ApproveByHr** — only after manager approved. Deducts balance. Raises HrApproved.

**RejectByHr** — only after manager approved. No balance change. Raises HrRejected.

**Withdraw** — employee pulls back before HR approves. Raises LeaveWithdrawn.

**Cancel** — only for fully approved leaves and only before the start date. Restores balance. Raises LeaveCancelled.

---

## Async Flows

I used the outbox pattern. The event gets saved in the same DB transaction as the leave request. A background relay picks it up and publishes it. Nothing is lost even if something crashes.

**Employee submits** → LeaveSubmitted goes to outbox → relay publishes it → Notifications sends manager a message.

**Manager approves** → ManagerApproved goes to outbox → HR gets notified, employee gets a status update.

**HR approves** → HrApproved goes to outbox → balance deducted, employee gets final confirmation.

**Anyone rejects** → ManagerRejected or HrRejected goes to outbox → employee gets notified with the reason.

**Daily 9AM worker** → checks for approved leaves starting tomorrow → sends reminders to employee and manager → marks as sent so it doesn't send twice.

---

## Solution Layout

Each module owns its own Domain, Application, and Infrastructure. The only shared thing is the base classes (Shared.Domain) and the outbox infrastructure (Shared.Infrastructure).

```
LeaveManagement.slnx
src/
  Shared/
    LeaveManagement.Shared.Domain/           ← AggregateRoot, IDomainEvent, IOutbox
    LeaveManagement.Shared.Infrastructure/   ← OutboxMessage, OutboxRelay, SharedDbContext

  Modules/
    Leave/
      LeaveManagement.Leave.Domain/          ← LeaveRequest, LeaveBalance, LeaveType, LeaveStatus, Events/
      LeaveManagement.Leave.Application/     ← ILeaveRepository, Commands/, Queries/
      LeaveManagement.Leave.Infrastructure/  ← LeaveDbContext, EfLeaveRepository, LeaveReminderWorker, LeaveModuleExtensions

    Approval/
      LeaveManagement.Approval.Domain/          ← ApprovalStep
      LeaveManagement.Approval.Application/     ← IApprovalRepository, EventHandlers/
      LeaveManagement.Approval.Infrastructure/  ← ApprovalDbContext, ApprovalModuleExtensions

    Notifications/
      LeaveManagement.Notifications.Domain/          ← LeaveAlert
      LeaveManagement.Notifications.Application/     ← INotificationService, EventHandlers/
      LeaveManagement.Notifications.Infrastructure/  ← NotificationsDbContext, EmailNotificationService, NotificationsModuleExtensions

  Host/
    LeaveManagement.Api/   ← Program.cs, Endpoints/LeaveEndpoints.cs

tests/
  LeaveManagement.Tests.Unit/   ← domain rule tests, no DB, no HTTP
```

Dependencies (→ means depends on):

```
Shared.Domain          →  nothing

Leave.Domain           →  Shared.Domain
Leave.Application      →  Leave.Domain, Shared.Domain
Leave.Infrastructure   →  Leave.Application, Shared.Infrastructure

Approval.Domain           →  nothing
Approval.Application      →  Approval.Domain, Shared.Domain
Approval.Infrastructure   →  Approval.Application, Shared.Infrastructure

Notifications.Domain           →  nothing
Notifications.Application      →  Notifications.Domain, Shared.Domain
Notifications.Infrastructure   →  Notifications.Application, Shared.Infrastructure

Api  →  Leave.Infrastructure, Approval.Infrastructure, Notifications.Infrastructure, Shared.Infrastructure
```

The modules never reference each other. Only the Api host wires all of them together.
