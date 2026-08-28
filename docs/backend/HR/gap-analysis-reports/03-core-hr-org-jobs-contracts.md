# Gap report: Core HR, Org, Jobs/Positions, Contracts (spec sections 5-8)

## 5.1 Organization Hierarchy
- Legal entity→facility→org unit tree: ✅ `Organization.cs`/`Facility.cs`/`OrgUnit.cs` (self-referencing, OrgUnitType: Campus/Building/Floor/Division/Department/Section/Unit/Ward/Team). Spec's "clinical service"/"location" not distinct types — closest fit Unit/Ward.
- **Effective-dated hierarchy changes**: ⚠️ PARTIAL. Only employee-assignment history is effective-dated (`EmploymentAssignment`). Org structure itself (OrgUnit/Facility/Organization) has no history — `Update()`/`Move()` overwrite in place.
- Unit head/acting manager w/ dates: ❌ MISSING. `OrgUnit.cs` has no head/manager field at all.
- **Dotted-line/secondary reporting**: ⚠️ PARTIAL — modeled at Position level only (`Position.FunctionalManagerPositionId`), NOT at Employee/assignment level (`Employee.CurrentManagerId`/`EmploymentAssignment.ManagerId` are single fields).
- **Circular reporting prevention**: ✅ for OrgUnit (`MoveOrgUnitCommandHandler.cs` walks ancestor chain, depth-1000 guard). ⚠️ PARTIAL for Position — only self-reference checked, no ancestor-walk for multi-hop cycles.
- Primary+secondary/temporary cross-dept/facility assignment: ✅ `AssignmentChangeType` enum (DepartmentTransfer/FacilityTransfer/Secondment/ActingAssignment/TemporaryAssignment/FunctionalTransfer).
- Stable org IDs for workflow platform: ✅ (GUID PKs, already consumed by Workflow engine).

## 5.2 Workforce Identifiers
- Unique employee number: ✅ `NumberingSequence.cs`+`HireEmployeeCommandHandler.cs`.
- **Immutable internal ID vs mutable number**: ✅ `Employee.Id` (GUID, never changed) vs `EmployeeNumber` (distinct field); no `ChangeEmployeeNumber` method exists yet though (functionally compliant, slightly stricter than spec).
- National ID: ⚠️ PARTIAL — exists unconditionally on every employee (masked via PII permission), not conditionally captured "only when legally required."
- Professional license IDs separate: ✅ `Credential.cs` is distinct from Employee.
- SSO/AppUser link: ✅ `Employee.AppUserId`/`UserId` nullable, independent of employee lifecycle.

## 5.3 Assignment Model
- Primary assignment w/ effective dates etc: ✅ mostly — schedule/payroll group not on `EmploymentAssignment` itself.
- Direct+functional manager: ⚠️ PARTIAL — functional manager only on Position, not Employee/assignment.
- **Primary profession/discipline, clinical/non-clinical classification**: ❌ MISSING entirely. No IsClinical/ClinicalClassification/Profession field on Employee/Assignment/Job/Position. `Job.RiskClassification` covers safety risk, not clinical categorization. `EmployeeType` has clinical-flavored values but is an employment-category enum, not discipline classification.
- Temporary/secondment/acting w/ dates+reason: ✅.
- History view of every transition: ✅ `EmploymentAssignment` ledger + `GetEmployee360TimelineQuery`.

## 6.1 Core Profile
- Names/demographics/contact: ✅. Employment number/status/hire date/original hire date: ✅. **Seniority date: ❌ MISSING** — confirmed via repo-wide search, no field exists anywhere.
- Facility/dept/position/manager/grade/FTE/location: ✅ resolvable via Position.
- Emergency contacts/dependents: ✅ `EmployeeDependent.cs` (beneficiaries not explicitly modeled).
- **Bank/payment field-level restriction+masking**: ✅ IMPLEMENTED WELL — `EmployeeDto.WithPiiMasked()` masks BankAccountNumber/Iban/NationalId/PassportNumber, gated by dedicated `hr:employees:pii:read` permission tier, separate from blanket read permission.
- Tax/social insurance IDs: ⚠️ not seen as distinct fields.
- Photo/badge: ❌ not found on Employee (EmployeeAssets tracks issued assets, no photo/badge-ref on profile).

## 6.2 Timeline and History
✅ Broadly implemented — `GetEmployee360TimelineQuery` aggregates hire/rehire, contracts, position/grade changes, transfers, salary changes, manager changes, leave, credentials, training, performance, disciplinary refs, offboarding. Real purpose-built aggregator, not a gap area.

## 6.3 Sensitive Section Segregation
- Payroll/bank restricted: ✅ real permission-gated masking.
- **Occupational health segregated**: ⚠️ PARTIAL — own controller (structurally segregated) but only blanket `[Authorize]`, no distinct permission code confirmed.
- **Disciplinary/investigation docs restricted**: ⚠️ PARTIAL — `DisciplinaryCasesController.cs` only blanket `[Authorize]`, no dedicated permission code (unlike EmployeeDocument's ConfidentialityLevel filtering).
- Identity docs protected from bulk download: N/A — no bulk-download endpoint exists at all (nothing to over-expose, but no purpose-built safeguard either).
- **Manager self-service minimal team data**: ✅ WELL DONE — `MssListTeamDocumentsQuery.cs` explicitly filters to Public/Internal only, excluding Confidential/Restricted, citing spec §91 in comment.

## 7.1 Job Catalog
✅ Mostly — `Job.cs` has code/Ar-En name/family/description/qualifications/education/experience/risk classification/working conditions. ⚠️ "Default grade/band range" — `Job.JobGradeId` links to ONE grade (single Level int), not a min-max band range. Standard working-hour profile/eligible shift types not found on Job (lives separately on Shift/EmployeeShiftAssignment).

## 7.2 Position Management
- **Position distinct from Job**: ✅ confirmed, `Position.JobId` references Job.
- Position number/facility/orgunit/costcenter/job/grade/FTE/budget/vacancy: ✅ all present.
- **Headcount control states**: ⚠️ PARTIAL — `PositionStatus` has only 4: Vacant/Filled/Frozen/Abolished. Spec wants 6 (missing PartiallyFilled, Future).
- **One-to-one vs multi-incumbent**: ❌ MISSING — strictly one-to-one, no incumbent-count/MaxIncumbents field anywhere.
- Position effective dates and history: ❌ MISSING — no EffectiveFrom/To, no history table (unlike EmploymentAssignment).
- Acting/temporary w/o destroying incumbent: ✅ partial via IsActingRole/IsTemporary booleans + AssignmentChangeType.ActingAssignment.

## 7.3 Establishment and Headcount Control
- Approved headcount by facility/orgunit/job: ✅ `WorkforceEstablishment.cs` (effective-dated).
- **Prevent/warn on exceeding**: ✅ hard prevent (always blocks, no warn-only configurable mode) — `CreatePositionCommandHandler.cs` returns `HeadcountExceeded` conflict.
- Budgeted vs actual headcount/cost: ✅ `WorkforceCostingCalculator.cs`, `WorkforcePlanningCalculator.cs`.
- **Forecast vacancies (resignations/expiry/retirement/expansion combined)**: ❌ MISSING as combined forecast — `PredictiveAnalyticsSummaryDto` covers pieces separately; doc-comment explicitly lists this as a deferred capability (no historical time series exists).

## 8.1 Contract Master
- Contract types: ✅ enum covers spec's list except "intern" (folded under Training/Temporary); fixed enum, not admin-configurable/extensible.
- Dates/probation/notice/FTE/hours/salary/benefits: ✅.
- Document version/signed attachment: ✅ Version, SupersedesContractId, EmployeeSignedAt/By, HrSignedAt/By; attachment via shared EmployeeDocument table.
- Renewal/expiry reminders/extension/amendment history: ✅ ExtendContract/ReviseContract(ContractRevisionType)/GetExpiringContractsQuery.
- **Contract status enum**: ⚠️ PARTIAL — `ContractStatus` = Draft/Active/Suspended/Terminated/Expired/Superseded (6) — **missing PendingSignature**. Signing tracked as metadata only; goes straight Draft→Active via Activate(), no distinct awaiting-signature state.

## 8.2 Employment Status
- **Status enum**: ❌ SIGNIFICANT GAP — `EmploymentStatus` = Active/OnLeave/Suspended/Terminated only (4). Spec wants 9: Pre-hire/Active/OnLeave/Suspended/Seconded/NoticePeriod/Terminated/Retired/Deceased. Missing 5 (Pre-hire, Seconded, Notice Period, Retired, Deceased); fixed C# enum, not admin-configurable reference table.
- Status change reason/effective date/audit: ⚠️ PARTIAL — `Employee.ChangeStatus()` just sets field + domain event on Terminated only; no reason/effective-date params at entity level (contrast: `EmploymentContract.Terminate(date, reason)` DOES capture both).
- Future-dated status changes not affecting current access early: ❌ likely MISSING — no evidence of future-effective-dated status change; ChangeStatus applies immediately.

## 8.3 Rehire
✅ WELL IMPLEMENTED — `RehireEmployeeCommandHandler.cs`: creates a NEW Employee row (new immutable Id) linked via `RehireOfEmployeeId` to prior terminated record (prior preserved, not overwritten); checks `OffboardingCase.RehireEligible` w/ HR override; auto-creates `ServiceBreak` row flagged against seniority/leave/benefits/end-of-service by default (policy-overridable per break).
⚠️ One deviation: `OriginalHireDate` is RESET on the new stint rather than carried forward — continuity expressed via `RehireOfEmployeeId`+`ServiceBreak` instead of a persisted true-original-hire-date. Defensible design, differs from literal spec wording.

## Summary of highest-priority gaps
No org-structure-level effective dating (only employee-assignment level); circular-hierarchy prevention exists for OrgUnit but not Position reporting chains beyond self-reference; dotted-line/functional manager modeled only at Position level; no OrgUnit head/acting-manager concept; PositionStatus missing PartiallyFilled/Future; positions strictly one-to-one, no incumbent count, no effective-dated history; ContractStatus missing PendingSignature; EmploymentStatus missing 5 of 9 states + no reason/effective-date/future-dating; no combined vacancy-forecast feature; no SeniorityDate field; rehire resets OriginalHireDate (compensated by ServiceBreak+RehireOfEmployeeId link).
