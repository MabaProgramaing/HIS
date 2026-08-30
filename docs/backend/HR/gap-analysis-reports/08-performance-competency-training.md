# Gap report: Performance, Competency, Training (spec sections 19-21)

## 19.1 Performance Cycles — ⚠️ Partial, states don't match spec
`PerformanceReviewCycle`: Draft/Active/Closed only — no eligibility-population rule, no template-by-job-family/grade. `PerformanceReview.Status`: Draft→InProgress→Submitted→Acknowledged (4 states) — does NOT match spec's Draft/self-review/manager-review/calibration/acknowledgement/completed:
- No distinct self-review state (only one ManagerComments field, no employee-authored self-assessment step first).
- No calibration state on the review itself — calibration happens out-of-band via separate CalibrationSession/CalibrationAdjustment applied after Submitted.
- No terminal "completed" state distinct from Acknowledged.

## 19.2 Goals and KPIs — ✅ Solid
`PerformanceGoal.cs`: GoalLevel (Corporate/Department/Team/Individual — real cascade), Weight, Target, Baseline, DueDate, ProgressPercent. Append-only `GoalProgressUpdate` ledger + LatestEvidence. Separate Manager/EmployeeRating fields. Objective vs competency separation enforced structurally (separate entity families).

## 19.3 Ratings — ✅ weighted calc real; ✅ calibration genuine; ❌ comment visibility open
- Weighted score: `PerformanceReviewCycle` stores 4 fixed weights (Goals/Competencies/Behavior/Attendance summing to 100); `Submit()` computes weighted OverallScore and snapshots it (cycle-weight edits don't retroactively rewrite submitted reviews). Fixed 1.0-5.0 scale, not admin-configurable arbitrary scale.
- Calibration: genuine cross-employee session, not per-review isolation. `CalibrationSession` groups reviews by cycle+OrgUnit/Facility scope; `CalibrationAdjustment` stores OriginalScore+AdjustedScore+mandatory Reason+AdjustedById, append-only. Satisfies "maintain original+calibrated separately" + "controlled override with reason."
- ⚠️ UI doesn't support real cross-employee comparison — calibrator manually types a raw performanceReviewId GUID into a text box; no grid listing session-scoped employees/reviews side-by-side. Session "membership" is implicit, not an explicit roster.
- ❌ **No restricted visibility of comments based on role/stage.** `ManagerComments`/`EmployeeComments` returned unconditionally to any caller passing blanket `[Authorize]` — no stage-based masking (e.g. hiding manager comments from employee before acknowledgement). Fully open.
- ✅ Historical retention exists naturally (reviews never deleted, append-only calibration adjustments).

## 19.4 Improvement Plans — ⚠️ Core PIP solid but missing cycle link
`PerformanceImprovementPlan.cs`: Issue/ExpectedImprovement/SupportProvided/Start/End/Outcome(InProgress/Extended/Successful/Unsuccessful) + child PipObjective rows; correctly refuses Successful close while objectives open. **But NO CycleId or PerformanceReviewId field at all** — only EmployeeId/ManagerId/HrRepresentativeId. Spec explicitly wants "link to performance cycle" — case-history separation honored, but the link itself doesn't exist.

## 20.1 Competency Catalog — ⚠️
Types covered (Clinical/Technical/Behavioral/Leadership/Administrative/Safety/Regulatory) + required-competency mapping to Position (IsMandatory flag) exist. **No competency LEVEL SCALE** (e.g. Novice/Intermediate/Expert or 1-5) — `Competency` is a flat Code/Name/Type lookup, `PositionCompetency` only has boolean IsMandatory, no RequiredLevel. Evidence requirement only free text on assessment record, not catalog-level.

## 20.2 Employee Competency Record — ✅/⚠️ mixed
`CompetencyAssessment` (append-only): Assessor/Date/Method/Score/Evidence/Expiry/Reassessment date; `EmployeeCompetency` folds into current-state row (Status/LastAssessedAt/ExpiryDate). History retained.
- ✅ Gap analysis REAL, computed: `GetCareerDevelopmentGapAnalysisQueryHandler.cs` joins target position's mandatory PositionCompetency against employee's EmployeeCompetency, returns CompetencyGapDto with IsGap. Since no level scale exists, it's status-match gap (presence-based), not numeric level-vs-level.
- ✅ **Competency validity genuinely gates scheduling** — `RosterConflictDetector.cs` raises ExpiredCompetency conflict (Warning) for Status==Expired employees. `ListEligibleForDepartmentQueryHandler.cs` (Staffing Pools) computes real eligibility requiring every mandatory competency at Competent AND unexpired + valid credentials — genuine cross-module integration, not disconnected tracking.

## 20.3 Qualifications and Education
Not deeply re-verified this pass; existing Credential/credential-compliance machinery suggests a parallel real verification model reused across modules. Recommend follow-up if sign-off needed.

## 21.1 Training Catalog — ✅
Mandatory training rules configurable, not hardcoded — `TrainingCourse.cs`: IsMandatory + 4 nullable scope fields (Position/Job/OrgUnit/Facility), same null=applies-to-everyone/most-specific-wins convention as LeavePolicy/PayrollComponent. ValidityMonths drives recurrence/expiry. No explicit CME/CPD credit field found on TrainingCourse (appears to be a gap, not independently confirmed against full entity list).

## 21.2 Enrollment and Completion — ✅
`TrainingEnrollment`: Enrolled→Completed/Failed/NoShow/Cancelled w/ Score/CertificateReference. Session cost tracking real (TrainingSession.Cost used by training report). No separate approval-workflow entity for paid/external training (deferred to shared workflow per code comments, not independently verified here).

## 21.3 Compliance Monitoring — ✅ all 4 items genuinely implemented as computed rollups
- Mandatory due/overdue + training matrix: `GetTrainingComplianceMatrixQueryHandler.cs` — real employee×course grid, per-cell status (Completed/Expiring/Expired/Missing/Scheduled), correct scope matching.
- Expiring certificates: `GetExpiringMandatoryTrainingsQueryHandler.cs` — expiry = last completion + ValidityMonths, look-ahead filter.
- Completion rate by dept: `GetTrainingReportQueryHandler.BuildComplianceAsync` — aggregates matrix, filterable by OrgUnit/Facility.
- Missing-training list: `BuildMissingTrainingAsync` — flattens matrix's Missing cells.

## Summary of key gaps
1. Performance review lifecycle lacks self-review/manager-review/calibration/completed states (only Draft/InProgress/Submitted/Acknowledged).
2. Comment visibility fully open — no role/stage restriction on manager vs employee comments.
3. Calibration session UI lacks cross-employee comparison grid (manual GUID entry).
4. PIP entity has no link to a performance cycle/review at all.
5. No competency "level scale" — gap analysis is presence/status-based, not level-based.
6. CME/CPD credit value not confirmed on TrainingCourse.
