# Gap report: Workforce Planning, Dashboards/Analytics/Reports, KPIs (spec sections 27, 31, 53)

## Section 27 — Workforce Planning, Budgeting and Vacancy Management

**27.1 Workforce Plan — ✅ mostly real.** `WorkforcePlanningCalculator.cs` computes current headcount/FTE from `Position` (Filled status), required headcount from `WorkforceEstablishment`, vacancies, turnover/absence rates, overtime hours/cost, labor cost (from real Payslip/PayslipLine), retirement-risk headcount — all live queries. Class doc comment candidly documents its own simplifications (turnover = terminations/current headcount, not true average; Required FTE left null rather than fabricated). Frontend `workforce-planning.page.ts` has real filters + per-org-unit table.

**27.2 Staffing Demand — ⚠️ partial gap: no scenario comparison.** "Scenario comparison for headcount/labor cost" does NOT exist — single forecast view only, no scenario A/B entity or UI. Demand assumptions (bed capacity/clinic volume/ratios) not modeled; calculator's own doc comment defers "Future Demand" to predictive-analytics, which itself lists "Workforce Demand Forecast" as undelivered. No hardcoded clinical ratios found (good, matches spec's warning).

## Section 31 — Dashboards, Analytics and Reports

- **31.1 Executive Dashboard — ✅ real aggregation, no mock data.** `GetExecutiveHrDashboardQueryHandler.cs` reuses `WorkforcePlanningCalculator` + real Payslip/Requisition/PerformanceReview queries for Payroll Cost, Open Requisitions, Avg Performance Rating, Training/Credential Compliance.
- **31.2 Workforce Operations Dashboard — ❌ does not exist as a distinct page.** Only 4 dashboards exist (clinical-workforce, compliance, executive-hr, payroll). No consolidated real-time ops dashboard (today's coverage, understaffed shifts, unresolved missing punches, on-call roster, overtime candidates vs approved).
- **31.3 Payroll Dashboard — ✅ present**, real data sourcing.
- **31.4 Compliance Dashboard — ✅ present, backed by real queries.** `DashboardMetrics.cs`: credential compliance, license expiration count, training compliance, vaccination compliance (correctly excludes untested doses from denominator).
- **31.5 Standard Reports (9 pages) — ✅ real filtering and export.** Real bound filters re-trigger queries; export is real backend CSV via same filtered query handler (not client dump); server-side pagination confirmed.
- **31.6 Reporting Rules — ❌ gap: no visible enforcement.** `ReportsController.cs` only has blanket `[Authorize]` — no row/field-level restriction by role, no scoping to manager's own org unit. No restriction preventing a "general manager" from exporting unrestricted payroll/health data. **Exports are unaudited** — `AuditLoggingBehavior.cs` only fires for handlers implementing `IAuditableAction`, and none of the Reports feature's handlers implement it. Reports query live transactional tables directly (functional, but not the separate reporting-model architecture the spec recommends — scalability note, not a bug).

## Section 53 — KPI Definitions

**All checked KPI formulas are REAL, none are placeholders** — most important finding of this report:
- Headcount: `filledPositions.Count` — real (driven off Position fill-state, not point-in-time employee snapshot).
- FTE: `filled.Sum(p => p.Fte)` — real.
- Vacancy Rate: `(requiredHeadcount - headcount)*100/requiredHeadcount` — real; frozen positions NOT separately reported (partial gap vs spec).
- Turnover Rate: `terminationsInPeriod*100/currentHeadcount` — real formula, documented simplification (not true average-workforce denominator), doc comment is candid about it.
- Absence Rate: `absenceDays*100/(currentHeadcount*daysInPeriod)` excluding ApprovedLeave — real; denominator is calendar days not scheduled/working days (documented gap).

**Documentation location:** only in XML doc-comments on calculator classes (`WorkforcePlanningCalculator.cs`, `TurnoverAnalyticsCalculator.cs`, `DashboardMetrics.cs`, predictive-analytics handler) — satisfies the *spirit* of spec 53 but not the letter: no user/admin-facing KPI dictionary exists, only developers reading source see the definitions. Effective-date/timezone/currency-normalization/refresh-frequency not explicitly addressed.

## Predictive Analytics (beyond spec scope, not a gap)
Explicitly rule-based, not ML — doc comment states "never a trained model," lists 4 explicitly-deferred capabilities (absenteeism/overtime/demand/recruitment forecasting) it refuses to fake. Legitimate, explainable heuristic, not a black box.

## Integration Hub cross-check
8 wired events declared in frontend models: EmployeeCreated, EmployeeActivated, EmployeePositionChanged, EmployeeTransferred, EmployeeTerminated, CredentialExpired, PrivilegeSuspended, PayrollFinalized. Overlaps well with typical lifecycle events — flagged for reconciliation against spec §35's event catalog (handled by the events/data-model agent).

## Priority Summary
1. No fake/hardcoded KPIs anywhere — dashboards are trustworthy.
2. Real gaps: 27.2 scenario comparison absent; 31.2 Workforce Operations Dashboard doesn't exist; 31.6 no field/row-level report restriction AND no export audit logging; KPI docs live only in code comments.
