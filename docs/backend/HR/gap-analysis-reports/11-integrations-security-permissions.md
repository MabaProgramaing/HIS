# Gap report: Cross-Module Integration, Security/Privacy/Audit, Roles (spec sections 32, 33, 51)

## §32 Cross-Module Integration
**32.1 No direct DB writes across modules — ✅.** No HR code references Billing/Inventory/EMR entities/DbSets directly (zero hits both directions). Payroll's GL "integration" is honest: `GeneratePayrollJournalEntryCommand.cs` generates a journal entry inside HR schema for a human to key into a real GL — comment states no GL module exists yet. Employee↔SSO linkage is Guid FK only (`Employee.UserId`/`AppUserId`), not cross-context navigation.

## §33.1 Authorization — separation checks
- **Payroll vs general HR — ✅ separated but coarse-grained.** `hr:payroll-runs:read/write` (+`hr:payroll-accounting:write`, `hr:payroll-components:*`) distinct from `hr:employees:read/write`, enforced via `AuthorizationBehavior`. **BUT** `hr:payroll-runs:write` is the SINGLE code covering Create/Calculate/Validate/Approve/Reject/Lock/Post/Cancel/Reverse — all 9 commands (see §33.2).
- **Occupational health vs general HR — ✅ separated.** `hr:occupational-health:read/write`, no overlap with `hr:employees:*`.
- **Employee relations vs general HR — ✅ separated.** `hr:disciplinary:*`, `hr:grievances:*` distinct from `hr:employees:*`.
- Controllers carry only bare `[Authorize]` — real gate is one layer down via `IRequirePermission` in the MediatR pipeline. **Fail-open pattern**: `AuthorizationBehavior` passes through UNCHECKED any request not implementing `IRequirePermission` (documented in code). Not exhaustively verified every HR command implements it — worth a follow-up sweep.
- PII masking is its own permission tier — ✅ `hr:employees:pii:read` gates unmasked National ID/Passport/Bank/IBAN, separate from read/write.

## §33.2 Segregation of Duties
- **Payroll maker/checker — ❌ NOT enforced. Highest-risk finding in this report.** `ApprovePayrollRunCommandHandler.cs`/`PostPayrollRunCommandHandler.cs` have NO check comparing acting user to run's creator. `ApproverId` is a CLIENT-SUPPLIED field in the request body, not derived from `ICurrentUserService` — handler only checks the Employee exists, never that it equals the caller or differs from whoever created/submitted the run. Create/Approve/Post ALL require the SAME permission code (`hr:payroll-runs:write`) — no permission-level barrier either. Anyone with that one permission can create→calculate→approve→post the same run end-to-end. No CreatedBy-vs-ApproverId comparison anywhere.
- **Employee bank/payment changes — ⚠️ partial.** `UpdateEmployeeBankingInfoCommandHandler.cs` double-gates (`hr:employees:write` + `hr:employees:pii:read`) — real extra friction but single-user gating, not maker/checker; one person with both permissions can silently change bank details with no second reviewer.
- **Admin/infra vs business access — ❌ contradicted by seed data.** `IdentitySeeder.cs` seeds ONE role `Administrator` and unconditionally grants it EVERY permission (`foreach (var permission in allPermissions) administrator.AddPermission(permission);`) — bundles infra config with `hr:payroll-runs:write`, `hr:occupational-health:write`, `hr:disciplinary:write`, `hr:employees:pii:read`, etc. Opposite of spec's explicit instruction. May be acceptable bootstrap-only default, but as shipped it's a real violation.
- Self-approval — not directly checked in generic Workflows runtime within search window; not exhaustively verified.

## §33.3 Audit Trail
**Structure — ✅ well-designed, append-only.** `AuditLog` entity: UserId/UserName/OccurredAtUtc(UTC)/Action/EntityName+Id/OldValueJson/NewValueJson. All `private init`, no Update/mutation method, `Features/Shared/AuditLog/` contains ONLY Queries, controller exposes only GET, `audit:log:read` is the only permission (no write/delete). Genuinely immutable by design.

**Coverage — ❌ NOT wired to HR at all.** Mechanism is opt-in via `IAuditableAction`, populated by `AuditLoggingBehavior.cs`. Repo-wide search found it implemented ONLY by Inventory commands (Warehouses/PurchaseOrders/Ledger/GoodsReceipts/CycleCounts) — **ZERO HR commands implement it.** Payroll approval/posting, bank-info changes, disciplinary actions, grievance resolutions, terminations, etc. generate NO AuditLog rows despite sound infrastructure existing. Only trace is blanket CreatedBy/UpdatedBy/DeletedAt/DeletedBy stamps (current-state last-actor only, no history/reason/old-new-values/correlation ID).

Also: even where wired (Inventory), `AuditLoggingBehavior` never populates OldValueJson/NewValueJson (always null in automatic path), and no correlation/session/source-app/device field exists on AuditLog at all — so even Inventory's trail wouldn't satisfy §33.3's old/new-value and correlation-ID bullets today.

## §33.4 Privacy
**Server-side masking — ✅ genuine, not just UI.** `EmployeeDto.WithPiiMasked()` masks NationalId/PassportNumber/BankAccountNumber/Iban via `SensitiveDataMasker.MaskExceptLast`, applied server-side in both GetEmployeeById and ListEmployees handlers, gated by dedicated `hr:employees:pii:read`. Real API-level masking confirmed at handler level.
Bulk export/retention/legal hold — not checked this pass, flagged for separate review (see report 13 on retention).

## §51 Role and Permission Model
**Permission granularity — ✅ good foundation.** Distinct codes for most spec role boundaries: hr:employees:*, hr:payroll-runs:*, hr:payroll-accounting:write, hr:occupational-health:*, hr:disciplinary:*, hr:grievances:*, hr:employees:pii:read, hr:privileges:read, hr:workflows:access, hr:ess/mss:access, audit:log:read.

**Actual role seed data — ❌ far short of spec's 13-role model.** `IdentitySeeder.cs` seeds only THREE roles: `Administrator` (all permissions), `Employee` (module:hr, hr:ess:access, hr:workflows:access), `Manager` (adds hr:mss:access). NONE of Payroll Officer, Payroll Finalizer, HR Officer, HR Manager/Director, Recruiter, Scheduler, Credentialing Officer, Occupational Health User, Employee Relations User, HR Auditor/Read-Only, or Technical Administrator exist as seeded roles. Spec says exact codes/roles aren't hard-coded identities — may be intentional "admin configures at deployment" — but nothing today demonstrates/tests any §51 separation (e.g. no "Payroll Finalizer" role proven to exclude data-entry, since the only write permission is the same one for both).

## Priority Summary
1. **❌ Payroll maker/checker (33.2)** — ApproverId is client-input, unchecked against creator; Create/Approve/Post share one permission. HIGHEST compliance risk.
2. **❌ Admin role bundles payroll/health/disciplinary access (33.2)** — IdentitySeeder grants Administrator every permission unconditionally.
3. **❌ AuditLog not wired to any HR command (33.3)** — sound infra, zero HR actions actually recorded.
4. **✅ Payroll/OccHealth/Disciplinary/Grievance permission separation (33.1)** — genuinely distinct codes, enforced in pipeline.
5. **✅ Server-side PII masking (33.4)** — real, permission-gated, handler-level.
6. **⚠️ §51 role seed data** — permission codes exist but only 3 of 13 spec roles bundled/seeded.
