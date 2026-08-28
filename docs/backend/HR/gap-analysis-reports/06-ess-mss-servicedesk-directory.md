# Gap report: ESS/MSS, Service Desk, Staff Directory (spec sections 15, 28, 29)

## Section 15.1 — Employee Self-Service (ESS)

| Capability | Status | Evidence |
|---|---|---|
| View profile/position/manager/contract | ✅ | `EssGetMyProfileQuery`, `EssListMyContractsQuery` — `EssController.cs:53-58,118-123` |
| Leave balances/history, roster/attendance, payslips, benefits, dependents, loans | ✅ | `EssController.cs:220-300` (`/leave-balances`, `/attendance`, `/payslips`, `/benefits`, `/dependents`, `/loans`) |
| Download certificates/documents | ✅ | `/hr/ess/documents`, `/hr/ess/letters` — `EssController.cs:110-116,373-378` |
| Submit leave/attendance-correction/shift-swap/overtime/expense/training-adjacent requests | ✅ | Dedicated commands per type: `EssSubmitAttendanceCorrectionCommand`, `EssCreateShiftSwapRequestCommand`, `EssCreateMyOvertimeRequestCommand`, `EssLeave.EssCreateMyLeaveRequestCommand`, `EssCreateMyExpenseClaimCommand` |
| **Submit profile/contact/bank/document CHANGE REQUESTS** | ⚠️ mixed — partial gap | see below |

- **Contact info: direct edit, no request/approval.** `PUT /hr/ess/profile/contact-info` → `EssUpdateMyContactInfoCommandHandler` calls `UpdateEmployeeContactInfoCommandHandler` directly and saves immediately (`EssUpdateMyContactInfoCommand.cs:21-37`). Contradicts spec's "change request" framing.
- **Bank account change: not a direct edit, but not a structured change-request entity either — a free-text HR ticket.** `TicketCategory.BankChange = 8`, routed through `HrTicket`. No old/new-value or IBAN schema fields.
- **"Employee data change"** = `TicketCategory.PersonalDataUpdate = 9`, same free-text-ticket treatment.
- No dedicated document/profile-picture change-request entity found.
- Confidential-comment separation unverified: `TicketCommentDto` is separate from `HrTicketDto.ResolutionNotes`, but no explicit internal/employee-visible flag confirmed.

## Section 15.2 — Manager Self-Service (MSS)

✅ Team roster/leave-calendar/attendance-exceptions/compliance, schedule/overtime/acting/vacancy actions, headcount/vacancy/overtime/absence/credential-expiry views — all present (`mss.page.ts` tabs: profile, attendance, roster, documents, probation, performance, goals, training, credentials, workforce, requisitions, salary-reviews).

❌ **"Future approvals should appear in a shared My Approvals inbox, not a duplicated HR-only approval engine" — violated.** MSS has its own inline **`approvals`** tab (`mss.page.ts:270-365`) with direct `approveLeave/rejectLeave/approveOvertime/rejectOvertime/approveCorrection/rejectCorrection/approveSwap/rejectSwap` methods. (Cross-reference: workflow-engine violation agent covers this in depth.)

## Section 15.3 — Request Type Registry

❌ **No registry exists.** Zero hits for a `RequestType` entity. Each request type is a separate hardcoded feature:
- Leave → `LeaveRequestsController`
- Attendance correction → `AttendanceAdjustmentsController`
- Shift swap → `ShiftMarketplaceController` / `ShiftSwapRequest`
- Overtime → `OvertimeController`
- Certificates, bank change, employee-data-change → folded into `HrTicket` as free-text categories, **no schema**
- Allowance/benefit → `BenefitsController` (enrollment, not "request")
- Loan/advance → `EmployeeLoansController`
- Training → enrollment-style, not generic "request"
- Transfer/secondment → **no dedicated entity found**
- Promotion → `PromotionsController` exists
- Resignation → **not found** as a distinct request/entity (only post-decision `OffboardingCasesController` exists)
- Compensation change → `CompensationChangeRequestsController` (best-modeled request type in the codebase, but still bespoke, not registry-driven)

`BusinessRuleDefinition` is registry-adjacent but only really wired to one action type (`RequireCredentialType`), not to request types/initiators/attachments.

**Verdict: hardcoded-per-feature, not a registry** — defensible architecturally but a real gap vs §15.3; adding "other policy-defined requests" requires new code every time.

## Section 28 — HR Service Desk and Case Management

✅ **Fully present, closely matches spec.** `HrTicket`: Category/Priority/EmployeeId/AssignedAgentEmployeeId/DueBy(SLA)/Status(Open→Assigned→InProgress→Resolved→Closed, +Escalated)/ResolutionNotes/ResolvedAt/ClosedAt. Full lifecycle commands exist (Create/AssignAgent/StartProgress/Escalate/Resolve/Close).
⚠️ Minor gaps: only `EmployeeId` link (no polymorphic link to specific related record); no attachment infrastructure (entity doc comment admits this is explicitly out of scope) — compounds with §15.3 gap.

## Section 29 — Staff Directory and Organizational Views

❌ **Does not exist at all — genuine gap, not a naming difference.**
- Zero hits for `staffdirectory`/`org-chart` anywhere in the repo.
- No `ActingManager`/`TemporaryManager`/effective-dated manager history concept exists — `Employee.CurrentManagerId` is a single current-value FK, no history table.
- Closest existing thing (Employees admin list) is explicitly NOT equivalent: searches only name/employee-number+facility/org-unit (no job/profession/location); it's a management CRUD screen, not a permission-filtered directory; it returns `BankAccountNumber`/`Iban`/`NationalId`/`PassportNumber` in the DTO (masked only behind a PII permission) — opposite of the spec's directory-should-never-expose-sensitive-fields intent.

**Bottom line: build from scratch** — no directory search, no org chart, no acting-manager tracking, no effective-dated manager history to build one on top of.
