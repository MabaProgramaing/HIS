# Gap report: Domain Events, Business Rules (non-workflow), API, Reliability, NFR (spec sections 35, 36, 37, 38, 39)

## Priority Findings

**(a) Outbox — ❌ HR bypasses the real transactional Outbox entirely.**
Codebase has a genuine transactional-outbox: `InProcessIntegrationEventPublisher` writes an `OutboxMessage` row in the SAME open transaction as the business change; `OutboxDispatcher.cs` drains Pending/Failed with retry. Inventory uses this correctly.
**HR does NOT use this pipeline.** Every HR domain-event handler instead calls `IntegrationMessageLogWriter.WriteAsync`, writing a DIFFERENT entity (`IntegrationMessageLog`) via its OWN SEPARATE `SaveChangesAsync` — doc-comment explicitly admits "a second, separate transaction from the one that raised the domain event." `IntegrationMessageLog.cs` comment: "every dispatch is synchronous in-process MediatR... there is no real failure/retry mechanism... Failed/DeadLettered are likewise never written by anything." No OutboxDispatcher-style retry/backoff/dead-letter for HR events — a failure silently drops the event after the business change is already committed. Directly contradicts spec 35.3 + 38.

**(b) Optimistic concurrency — ⚠️ DB plumbing present, API contract absent.**
All 162 HR EF configs set `RowVersion.IsConcurrencyToken()` — DB-level tokens universal. BUT zero references to RowVersion/ETag/If-Match anywhere in Application layer or controllers. No update/approve/transfer command carries a version field. Handlers load-mutate-save within one request — can't catch the real "stale read across two requests" scenario spec 37.1/38 calls out. Looks implemented, isn't functionally wired end-to-end.

**(c) Money/currency — ❌ No currency on core monetary entities.**
A proper `Money` value object exists (`ValueObjects/Money.cs`, Amount + validated 3-letter ISO currency) but is used NOWHERE in HR. `PayrollRun`/`Payslip`/`PayslipLine`/`PayrollComponent`/`SalaryBand`/`SalaryStep`/`EmploymentContract`/`CompensationChangeRequest` store bare `decimal` fields with NO currency column at all. Lone exception: `ExpenseClaim`/`ExpenseClaimLine` carry a parallel bare `string Currency` (not the Money VO). Direct violation of spec 36 "all monetary amounts carry currency."

**(d) Bulk import — ❌ Essentially absent.**
- Employee migration/import (dry-run+validation report): not found.
- Attendance device import: exists (`IngestDevicePunchesCommandHandler.cs`) but NO deduplication — inserts every incoming punch unconditionally; only indexes are non-unique, so a resent batch isn't caught.
- Opening leave balances as ledger transactions: enum value `LeaveLedgerEntryType.OpeningBalance` exists but NO command/controller ever posts one — unreachable from the API.
- Historical contract/assignment import: not found.
- Payroll opening/YTD import with reconciliation: not found — YTD fields computed forward-only via Lock(), never seeded from a prior system.
All HR data entry today is genuinely one-record-at-a-time via UI/API.

## 35.1 Event Envelope — ❌
`IDomainEvent` requires only `OccurredOn`. Inspected several domain events — all thin DTOs with just business fields + timestamp. Missing across the board: EventId, EventVersion, CorrelationId/CausationId, Actor/User reference, tenant/facility scope (`PayrollFinalizedDomainEvent` is a partial exception, carries FacilityId). The richer envelope (IntegrationEvent/OutboxMessage — carries EventId/SchemaVersion/CorrelationId/CausationId/ActorId/FacilityId) EXISTS in the codebase but HR events never flow into it — see (a).

## 35.2 Representative Events — ⚠️ 8 of ~30 implemented
Found: EmployeeCreated, EmployeeActivated, EmployeePositionChanged(~AssignmentChanged), EmployeeTransferred(~TransferApplied only, no TransferRequested), EmployeeTerminated(Terminated only, no TerminationInitiated), CredentialExpired, LeaveRequestSubmitted, PayrollFinalized. Extra: PrivilegeSuspendedIntegrationEventHandler (not in spec catalog).
Missing entirely: ManagerChanged, all 3 Contract.* events, Credential.Added/Expiring, Roster.Published, Shift.Assigned/Changed, Attendance.PunchReceived/ExceptionCreated/ExceptionResolved, Leave.ApprovalOutcomeRecorded/Finalized, Overtime.Requested/ApprovalOutcomeRecorded, Payroll.RunCalculated/PostingRequested, Performance.ReviewDue, Training.Due, Employee.TransferRequested, Employee.TerminationInitiated, Clearance.Completed.

## 35.3 Event Rules — ❌
Outbox: see (a). Dedup-by-EventId: ❌ — IntegrationMessageLog has no stable spec-meaningful EventId (correlation id is a fresh Guid per write, not propagated). Schema versioning: ❌ — no EventVersion field anywhere in HR payloads. Immutable-finalized-payroll compensating-events: ⚠️ partially honored operationally (ReversePayrollRunCommandHandler exists as compensating mechanism) but not deeply verified.

## 36 Business Rules (non-workflow subset)
- "No payroll component applied twice from same source transaction" — ⚠️ Partial. Within one still-open PayrollRun, recalc soft-deletes+regenerates PayslipLines, loan installments guarded via `previousLoanRepaymentAmounts`. BUT `OvertimeRequest`/`CallBackEvent`/`OnCallActivation` have NO PayrollRunId/IsPaid/consumed marker — nothing structurally prevents the same validated record being pulled into a second overlapping off-cycle run and paid twice.
- "All monetary amounts carry currency" — ❌, see (c).

## 37.1 API Design — Mostly ✅
Versioned routes confirmed (`api/v{version}/hr/...`). Consistent ProblemDetails via shared extension. Pagination present on list endpoints. Idempotency-Key header support REAL: `IdempotentAttribute` caches responses per header for 24h, applied to Employees.Hire/Rehire, LeaveRequests.Create, Overtime submit, one Attendance mutation endpoint. Optimistic concurrency: ⚠️ see (b).

## 37.3 Bulk Import — ❌ See (d).

## 38 Reliability, Concurrency, Data Integrity
- Transactional boundaries — ⚠️ Mixed: ledger/payslip writes generally share parent unit-of-work SaveChanges, but event/integration-log write is an EXPLICIT SEPARATE transaction (see a) — real gap on the event side specifically.
- Optimistic concurrency for assignment/leave/payroll/roster — ⚠️ see (b).
- Outbox retry/backoff/dead-letter — ❌ N/A since HR doesn't route through the real Outbox.
- Exactly-once via idempotency — ⚠️ Partial: inbound HTTP idempotency-key exists; no equivalent for HR's own outbound event delivery (no real outbound delivery/retry to dedupe).
- Payroll reproducible from versioned inputs — ⚠️ Calculate handler does a real gross-variance-percent check (real "validation totals" evidence), but PayrollComponent rows are live/mutable reference data with NO dated snapshot per run — recalculating a past run after a rule change would silently use TODAY's rules.
- Long-running jobs w/ progress/status — payroll calc runs synchronously in-request over all facility employees; no job/progress abstraction for payroll calc, roster generation, or (nonexistent) bulk import.

## 39 Non-Functional Requirements
Only directly-evidenced items checked:
- 39.3 "No loss of committed outbound events when notification/workflow service is down" — ❌ directly contradicted by (a): IntegrationMessageLog writes have no retry/dead-letter, transient failure silently loses the event.
- 39.5 "Metrics for outbox backlog" — N/A for HR (HR events never enter the Outbox that has backlog visibility).
- 39.1/39.2/39.4 — not verifiable either way from this pass.

## Key File Citations
- `Domain/Events/*.cs` (thin domain events)
- `Application/Features/Hr/Integration/EventHandlers/IntegrationMessageLogWriter.cs`, `EmployeeCreatedIntegrationEventHandler.cs`
- `Domain/Entities/Hr/IntegrationMessageLog.cs`
- `Application/Common/Integration/OutboxDispatcher.cs`, `Persistence/Integration/InProcessIntegrationEventPublisher.cs`
- `Domain/ValueObjects/Money.cs` vs `Domain/Entities/Hr/{PayrollRun,Payslip,PayslipLine,PayrollComponent,SalaryBand,SalaryStep,EmploymentContract,CompensationChangeRequest}.cs`
- `Application/Features/Hr/PayrollRuns/PayrollCalculationRunner.cs`
- `Application/Features/Hr/RawAttendance/Commands/IngestDevicePunches/IngestDevicePunchesCommandHandler.cs`
- `Presentation/GreenLand.API/Middleware/IdempotentAttribute.cs`, `Controllers/Hr/{Employees,LeaveRequests,Overtime,Attendance}Controller.cs`
- `Persistence/Configurations/Hr/*.cs` (RowVersion concurrency tokens)
