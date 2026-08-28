# Gap report: Policy/Config Mgmt, Data Migration, Data Quality, Retention, Ops (spec sections 45, 49, 50, 52, 54)

## §45 Policy, Rules and Configuration Management
**45.1 Policy Categories — ⚠️ PARTIAL.** All listed policy types exist as concrete entities: `LeavePolicy.cs`, `PayrollComponent.cs`, `EndOfServicePolicy.cs`, `OvertimeRequest.cs`/`OvertimeType.cs`. No attendance grace/rounding/lateness POLICY entity found — only calculation logic in `AttendanceCalculator.cs`, closer to hardcoded than admin-configurable.

**45.2 Policy Versioning — ❌ MISSING.** `LeavePolicy.cs`, `LeaveType.cs`, `PayrollComponent.cs`, `EndOfServicePolicy.cs` — NONE have EffectiveFrom/EffectiveTo/version-identifier fields. Each has a mutable `Update(...)` overwriting fields in place, only Activate()/Deactivate() as lifecycle flags — no historical version queryable after edit. Payroll/leave/attendance results don't carry a policy-version reference back to the producing rule. "Audited with before/after values" also NOT met: `UpdateLeavePolicyCommand.cs` doesn't implement `IAuditableAction`; where commands DO implement it, the audit row only records "{CommandName} executed successfully" + entity id — no before/after field diff. Net: future-dated policy prep, effective-dated versions, reproducible historical calculations all absent.

**45.3 Policy Simulation and Validation — ❌ MISSING (confirmed).** Zero matches for PreviewPolicy/ImpactReport/AffectedPopulation/SimulatePolicy/PolicyImpact anywhere. No preview-affected-population feature, no formula-validation-against-invalid-ranges tooling, no impact-report mechanism. Unsurprising since 45.2's versioning substrate doesn't exist.

## §49 Data Migration, Opening Data, Legacy Transition
**49.1-49.3 — ❌ MISSING (business-data migration tooling).** Only real hits for Import/BulkImport/OpeningBalance/LegacyImport: `RawAttendance/Commands/IngestDevicePunches` (real-time device ingestion, NOT legacy bulk import). No employee bulk-import command, no opening-leave-balance import, no historical-contract import, no dry-run/validation-report/reconciliation-count for any HR business-data domain. What exists (`AddInventoryIntegrationReadiness`, `AddHrIntegrationHub`) are EF Core schema migrations, explicitly excluded from this section's intent. No cutover/freeze/reconciliation workflow found; `LeaveLedgerEntry.cs` exists as target model but nothing populates it from a migration source.

## §50 Data Quality, Duplicate Prevention, Master-Data Governance
**50.1 — ⚠️ PARTIAL.**
- Unique/immutable identifiers: ✅ `HireEmployeeCommandHandler.cs` checks employee-number uniqueness + exact-match National ID uniqueness before creating an Employee.
- Configured duplicate-candidate detection (fuzzy name+DOB+contact): ❌ MISSING for HR. Exists for EMR patients (`FindDuplicateCandidatesQueryHandler.cs` under `Features/Emr/Patients/Queries/`) but NO equivalent for HR employees — notable gap given the EMR precedent already exists in the SAME codebase to copy from.
- Invalid date-sequence prevention: ✅ present but scattered/validator-layer only: `CreateContractCommandValidator`/`ReviseContractCommandValidator` (EndDate>=StartDate), `CreateCredentialCommandValidator` (ExpiryDate>=IssueDate). No explicit check for "termination before hire" or "assignment outside employment period" specifically.
- Reason codes for sensitive corrections: not verified in depth, no strong evidence either way.

**50.2 Master Data Ownership** — not deeply investigated (organizational principle); no contradicting evidence found (HR stores references/mappings rather than owning Finance accounts, e.g. `PayrollAccountMapping.cs`).

## §52 Retention, Archival and Record Lifecycle
**52.1/52.2 — ❌ MISSING (confirmed).** Zero matches for RetentionPolicy/RetentionPeriod/ArchivalPolicy/LegalHold/IsArchived/ArchiveDate/DataRetention anywhere (unrelated "retention rate" turnover-analytics hits don't count). No archived-employee-queryable mechanism beyond ordinary soft-delete, no partitioning/archival strategy for punch/audit/payroll-line tables, no anonymization-vs-legal-hold workflow. Honest, expected gap for a system at this stage.

## §54 Operational Administration and Supportability
**54.1 — ⚠️ PARTIAL.**
- ✅ Attendance/payroll recalculation: `RecalculateAttendanceCommand`+`AttendanceRecalculationRunner.cs` give genuine controlled recalc for a date range/employee. `ReversePayrollRunCommandHandler.cs` gives controlled reversal.
- ⚠️ Inbox/integration inspection exists but READ-ONLY: `IntegrationHubPage` lists `IntegrationMessageLog` rows with filters/payload/error detail but NO retry/reprocess button (confirmed reading full component — only list/pagination). Inventory-side `InventoryIntegrationController.cs` likewise a single read-only GET diagnostics endpoint, no retry endpoint.
- ❌ No manual "retry failed outbox publication" admin action anywhere — only fully automatic `OutboxDispatcherHostedService.cs` (30s poll, re-publishes Pending/Failed) — a background safety net, not operator-triggered, and belongs to Inventory integration boundary, not HR.
- ❌ HR's own integration mechanism explicitly documented as NOT having real retry/dead-letter behavior: `IntegrationMessageLog.cs` doc comment states dispatch is synchronous in-process MediatR today, so RetryCount/ErrorMessage/Failed/DeadLettered "sit unused at their defaults today" — honestly-flagged placeholder, not working capability.
- ❌ No "reprocess failed attendance import without duplicating punches" tool, no "repair invalid integration mapping" audited tool found.

**54.2 — ❌ MISSING for the specific checks requested.** `Program.cs` registers only `AddNpgSql`+`AddRedis` health checks at `/health/live`/`/health/ready`. No health check for outbox backlog, oldest-unpublished-event age, background job health (Hangfire runs but isn't health-checked), attendance ingestion backlog, inbox failure/rejection count, or payroll job state/last successful run. `GetIntegrationDiagnosticsQueryHandler.cs` exists but is a separate on-demand query, not wired into health-check pipeline, and is Inventory-scoped not HR.

**54.3 Runbooks** — not evaluated (documentation artifact); no evidence of operational runbook docs encountered incidentally.

## Summary
Confirmed gaps: 45.2 (no policy versioning/effective-dating anywhere), 45.3 (no simulation/impact-report), 49.1-49.3 (no HR business-data migration/import tooling, only EF schema migrations), 50.1 duplicate-candidate detection (exists for EMR patients, absent for HR — copy-the-pattern opportunity), 52.1-52.2 (no retention/archival/legal-hold concept), 54.2 (health checks generic DB/Redis only). Partial credit: 50.1 exact-uniqueness + date-sequence validation exist but narrow/scattered; 54.1 has real attendance recalc + read-only integration inspection but no manual retry/reprocess admin actions, and HR's own integration-event mechanism openly documents itself as lacking real retry capability.
