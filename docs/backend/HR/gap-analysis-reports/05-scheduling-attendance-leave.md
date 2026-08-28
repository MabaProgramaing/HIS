# Gap report: Scheduling, Rosters, Attendance, Leave, Calendars (spec sections 12, 13, 14, 46)

## §12. Workforce Scheduling, Rosters, Shifts and On-Call

**12.1 Shift Definitions — ✅.** `Shift.cs`: code/name, start/end TimeOnly, CrossesMidnight bool, BreakMinutes, GracePeriodMinutes, min/max hours, NightWindowStart/End, per-shift WeekendDay1/2, FacilityId scoping. ShiftType enum covers Day/Evening/Night/Split/etc. Gap: weekend/calendar fields live per-shift, not on a separate facility/employee-group calendar (see §46.1).

**12.2 Roster Planning — ✅.** `RosterPeriod.cs` + `RosterPeriodStatus` (Draft→Review→Approval→Published→Modified→Locked→Closed) — fuller lifecycle than spec's Draft→Published→Locked. `RosterEntry.cs`, `RosterEntryChangeLog.cs` give version/adjustment history.

**12.3 Hospital Coverage Rules — ⚠️.** `RosterRequirement.cs` models min staffing by org-unit/shift/job/day-of-week/grade-level — real enforcement. `RosterConflictDetector.cs` actively checks: Understaffing (Blocking/Critical severity), DoubleBooking, RestViolation (hardcoded 11-hour min), MaxConsecutiveShiftViolation (hardcoded 6-day cap), ExpiredCompetency, InvalidCredential — genuine validation, not cosmetic.
Gaps: (1) skill-mix "designated charge nurse" style rules not modeled (only job+min-grade-level). (2) Rest-period/max-hours are **hardcoded constants**, not policy-configurable as spec demands. (3) Overstaffing / max-simultaneous-leave-per-unit thresholds explicitly NOT implemented (code comment admits it). (4) Excessive-overtime and leave-conflict checks explicitly skipped per code comment.

**12.4 On-Call and Standby — ⚠️.** `OnCallAssignment.cs` only has EmployeeId/OrgUnitId/Type/ScheduledStart/End — **missing** priority, backup person, location/service fields spec requires. `OnCallActivation.cs` covers call-in event/response/arrival/duration/allowance — good. No overlap-prevention check found.

**12.5 Shift Swap and Replacement — ❌ highest-risk finding.** `ShiftSwapRequest.cs` has Swap/Offer/Pickup types, Pending→Approved/Rejected/Cancelled lifecycle, audit fields. But **neither `CreateShiftSwapRequestCommandHandler.cs` nor `ApproveShiftSwapRequestCommandHandler.cs` validates replacement employee's job/skill/credential/location/rest-rule eligibility** — only double-booking + roster-lock checks exist. Directly contradicts spec 12.5. Entity doc-comment claims validation "happens in the Application layer" but the actual handler code doesn't do it — currently effectively a blind swap.

## §13. Attendance, Time Capture and Time Exceptions

**13.1 Time Capture Sources — ✅.** `RawAttendanceTransaction.cs` has Source enum, DeviceId, ImportBatchId. `AttendanceAdjustmentRequest` is the controlled manual-entry path.

**13.2 Raw Punch Preservation — ✅ verified solid.** `RawAttendanceTransaction` is genuinely immutable/append-only (private ctor + static Create, no Update/Delete). Stores DeviceId/EmployeeId/PunchTimestamp/PunchType/Source/Location/RawData/ImportBatchId/ReceivedAt. Corrections flow through `AttendanceAdjustmentRequest`, which only overlays `AttendanceRecord.AdjustedCheckInAt/Out` (private setters via `SetAdjustedTimes`) — original punch never touched. Proper two-table (raw vs derived) architecture.

**13.3 Attendance Calculation — ✅.** `AttendanceCalculator.cs` is a pure function; explicitly handles `shift.CrossesMidnight` in span/expected-end math — cross-midnight IS implemented. `AttendanceRecord.LastCalculatedAt` exists but no explicit policy-version field for explainability (minor gap).

**13.4 Attendance Exceptions — ✅ mostly.** `AttendanceRecord` flags HasMissingPunch/IsAbsent/late/early/overtime minutes. `AttendanceAdjustmentRequest/Type/Stage/Status` model correction workflow with approval stages. No dedicated "unmatched punch / device anomaly / schedule mismatch" exception-type taxonomy — underlying facts captured but not as named categories matching spec's exact list.

**13.5 Period Closing — ❌.** **No `AttendancePeriod` entity or Open/Review/Closed/Exported-Posted state machine exists anywhere.** Closest analog: `PayrollRunStatus` (Locked/Posted) used by `ApproveLeaveRequestCommandHandler.IsPayrollPeriodLockedAsync` to block leave approval overlapping a locked payroll run — real but protects payroll, not attendance; not verified to also guard `AttendanceAdjustmentRequest`. Genuine gap: no attendance-specific period-closing guard.

## §14. Leave and Absence Management

**14.1 Leave Type Definition — ✅.** `LeaveType.cs`+`LeavePolicy.cs`: eligibility (EmployeeType/Gender/MinJobGradeLevel/MinServiceMonths/RequiresProbationComplete/FacilityId), accrual frequency/amount, CarryForwardAllowed/MaxDays, ExpiryMonthsAfterYearEnd, AllowEncashment/MaxEncashmentDaysPerYear, AllowNegativeBalance/MaxNegativeBalanceDays, Min/MaxRequestDays, RequiresAttachmentAboveDays. Matches spec almost field-for-field. Half-day supported; explicit partial-hour not seen.

**14.2 Leave Balance Ledger — ✅ passes exactly as specified; most important check in this whole domain.** True ledger, not a mutable number. `LeaveLedgerEntry.cs` append-only (private ctor + static Create) with `EntryType` (OpeningBalance/Accrual/Consumption/Reservation/ReservationRelease/Adjustment/Expiry/Encashment/CarryForward — 9 types covering everything spec lists), Amount, EffectiveDate, ReferenceType/Id, Notes. `LeaveBalance.cs` is a projection whose buckets move ONLY via single `Apply(entryType, amount)` method. `LeaveLedgerPoster.PostAsync` is the sole enforced write path, pairing ledger row + balance Apply in one transaction. Exemplary implementation.

**14.3 Leave Request Validation — ✅.** `CreateLeaveRequestCommandHandler.cs` checks: employee exists, policy match, probation block, min-service-months, date-range/half-day consistency, working-days calc (calendar vs working-day support implied), min/max request days, attachment threshold, balance sufficiency w/ negative-balance limits. Overlapping-leave-conflict and roster/shift-conflict checks NOT seen in this handler — flagged as possible gap, not fully confirmed absent.

**14.4 Target Approval Flow — ✅ (deliberately simple, appropriate for pre-integration state).** `LeaveRequest.AdvanceApproval()` does fixed 2-stage chain (ManagerReview → optional HrReview → Approved), RequiresHrApproval snapshotted from policy at submission. Hardcoded rather than dynamic/org-hierarchy-driven, but spec explicitly expects this to be temporary until shared platform exists — not a violation, just not yet dynamic.

**14.5 Finalization — ✅ reservation vs consumption genuinely two distinct steps.** `CreateLeaveRequestCommandHandler` posts `Reservation` at submission (before approval). `ApproveLeaveRequestCommandHandler` posts `Consumption` only once Approved is reached, and re-runs `AttendanceRecalculationRunner` for every date in range so `AttendanceRecord.IsOnApprovedLeave` updates immediately. Cancellation's ledger reversal (`ReservationRelease`) not directly traced in `CancelLeaveRequestCommandHandler.cs` (not opened) but enum type exists to support it.

## §46. Calendars, Holidays and Working-Time Foundations

**46.1 Calendar Model — ⚠️.** No standalone multi-calendar entity by country/facility/employee-group/payroll-group — weekend definitions live per-Shift (WeekendDay1/2), so two shifts at same facility could disagree on weekend days. `PublicHoliday.cs` supports facility-scoped holidays (FacilityId nullable=global) but only single HolidayDate, no effective-date range/versioning for historical reproducibility. Cross-midnight business-date handling confirmed present in AttendanceCalculator (implicit via calc, not an explicit stored "business date" artifact). DST/timezone: `AttendanceCalculator` takes `TimeZoneInfo` param and does `ConvertTime` — handled at calc time; no dedicated per-facility timezone entity found.

**46.2 Holiday Work — ❌.** No explicit anti-double-pay logic found — `AttendanceCalculator` computes HolidayMinutes/NightMinutes/WeekendMinutes/OvertimeMinutes somewhat independently (e.g. holiday minutes = full workingMinutes when isHoliday, separate from overtimeMinutes calc) — same worked interval could contribute to multiple premium buckets without an explicit stacking guard. Time-off-in-lieu for holiday work not modeled (only OnCallActivation.Allowance as monetary premium). Holiday versioning/effective-dating absent (see 46.1).

## Priority Gaps (highest risk first)
1. Shift swap eligibility validation missing (§12.5) — real risk, doc comments imply it should exist but doesn't.
2. Attendance period Open/Review/Closed/Exported states don't exist (§13.5).
3. Rest/max-hours rules hardcoded, not policy-configurable (§12.3).
4. No holiday/night/overtime stacking-prevention logic (§46.2).
5. On-call model lacks priority/backup/location fields (§12.4).

## What's solid (no action needed)
- Immutable raw punch vs derived AttendanceRecord (§13.2) — cleanly separated, append-only.
- Leave balance ledger with 9 entry types, single Apply mutation path (§14.2) — exemplary.
- Reservation-then-consumption two-step leave finalization (§14.5).
- Cross-midnight shift math in both AttendanceCalculator and RosterConflictDetector.
- Real, enforced roster coverage/rest/double-booking/consecutive-day/credential conflict detection (§12.3) — not cosmetic.
