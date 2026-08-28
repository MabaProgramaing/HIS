# Gap report: Recruitment, Onboarding, Credentialing (spec sections 9-11)

## 9.1 Vacancy Requisition — ✅ mostly, ⚠️ approval-routing deviation
`RecruitmentRequisition.cs` captures position/type/vacancy count/justification/budget/expected salary range/hiring manager/recruiter/priority/target date/channel. RequisitionStatus: Draft→PendingApproval→Approved→Published→OnHold→Closed/Cancelled, auto-close at fill target.
⚠️ **Spec deviation**: spec says approval routing should be deferred to shared workflow — code instead bakes a HARD-CODED 4-stage chain directly into the entity (`RequisitionApprovalStage`: DepartmentManager→HR→Finance→Executive via `AdvanceApproval()`), rather than using the shared Workflow Engine that already exists. Opposite of what spec asked.
⚠️ "Budget reference" — code stores raw `decimal? Budget`, not a link to a Budget/CostCenter record.

## 9.2 Candidate Management
✅ Profile fields present (`Candidate.cs`): contact/current employer-salary/expected salary/notice/availability/specialty/source(incl. Referral validation)/consent timestamp/blacklist flag/active flag. CandidateDocument/Education/EmploymentHistory cover CV/history.
❌ **No duplicate candidate detection.** `CreateCandidateCommandHandler.cs` only checks candidate-number uniqueness + referring employee exists — no email/national-ID/name+DOB fuzzy match. Confirmed via repo-wide grep (only near-miss is an EMR-patient dedup feature, unrelated).
⚠️ **Status pipeline differs substantially**: spec wants 10 stages (Applied/Screening/Shortlisted/Interview/Assessment/ReferenceCheck/Offer/Hired/Rejected/Withdrawn). Actual `ApplicationStage` has 17: Applied/Screening/Shortlisted/HrInterview/TechnicalInterview/DepartmentInterview/ClinicalInterview/Assessment/CredentialVerification/ReferenceCheck/BackgroundCheck/MedicalExamination/OfferPending/OfferSent/Accepted/Rejected/Hired — richer superset (splits Interview into 4, Offer into 3, adds Credential/Background/Medical), needs reconciliation/sign-off as a real behavioral difference.
❌ **"Withdrawn" is genuinely missing** — no withdraw path exists (only MoveToStage/Reject/MarkHired); a withdrawing candidate would be force-fit into Rejected, losing semantic distinction.
⚠️ Interview.Notes is plain string, no confidentiality/restricted-visibility flag (unlike ConfidentialityLevel pattern used elsewhere).

## 9.3 Interview and Assessment — ✅ Solid
Interview/InterviewPanelMember/InterviewScorecard + InterviewType/Status/Recommendation give panel/schedule/scorecard/recommendation. Competency/CompetencyAssessment(Result) cover role-specific templates. `ApplicationComparisonPage` does exactly what spec asks — structured side-by-side table (interview count, scorecard count, avg technical/behavioral/clinical/overall scores, recommend counts).
⚠️ Reference/background checks tracked only as pipeline stages, no dedicated outcome entity (Pass/Fail/Flagged) beyond just moving past the stage.

## 9.4 Offer Management — ✅ versioning solid, ❌ conversion missing
`Offer.cs`: Version/SupersedesOfferId + full status lifecycle (Draft→PendingApproval→Approved→Sent→Accepted/Declined/Withdrawn/Expired/Superseded), dedicated ReviseOffer command creates new version + marks prior superseded.
❌ **"Conversion of accepted candidate to pre-hire employee without re-keying data" — NOT implemented.** No ConvertToEmployee/ConvertCandidate command exists anywhere. `AcceptOfferCommandHandler.cs` only flips offer/application status — never touches Employee. `HireEmployeeCommand.cs` takes NO CandidateId/ApplicationId at all — fully independent fields HR staff must re-key from scratch even though the same data exists on Candidate/Offer. Real, spec-called-out gap.

## 10.1 Pre-Employment Checklist — ✅
`PreEmploymentController.cs` + generic checklist mechanism (InitiatePreEmploymentChecks, RecordPreEmploymentCheckResult). Badge/IT/uniform modeled as reference-only tasks, consistent with not owning those provisioning systems.

## 10.2 Onboarding Plan — ✅ well-modeled template/instance, ❌ no activation gate
Two-tier pattern exactly as spec'd: `OnboardingTemplate` scoped by Job/EmployeeType/OrgUnit/Facility; `OnboardingTemplateTask` (owner role/due-days/mandatory/evidence/sequence); at start, tasks SNAPSHOTTED into `OnboardingTaskInstance` (due date/owner/evidence note/Complete-Skip) so template edits don't retroactively affect in-flight checklists — deliberate good design.
❌ **"Employee activation requires configurable mandatory gates" — NOT implemented.** `SetEmployeeActiveCommandHandler.cs` is a bare Activate()/Deactivate() toggle with NO check against OnboardingInstance/TaskInstance completion. Incomplete mandatory tasks don't block activation today.

## 10.3 Probation — ✅ close match
`ProbationRecord`(period/CurrentEndDate/ExtensionCount/status), `ProbationReview`(type/date/reviewer/1-5 rating/notes/outcome), `ProbationOutcome`(ConfirmEmployment/ExtendProbation/ImprovementPlan/TerminateEmployment). Extension enforces new end date later than current. No separate "manager evaluation form" entity distinct from ProbationReview, but fields cover same ground.

## 11.1 Credential and License Registry — ✅ Very thorough
`Credential.cs`: category/number/issuing authority-country/issue-expiry dates/CredentialVerificationStatus(Draft→PendingVerification→Verified/Rejected+Suspended/Reinstated/Revoked/Expired)/IsPrimarySourceVerified/verifier fields. **Renewal history preserved, not overwritten**: Version/SupersedesCredentialId/IsCurrentVersion — renewal creates new row, marks old superseded (mirrors EmploymentContract pattern). `CredentialVerification.cs` is a separate append-only PSV attempt log. No delete path on either entity.

## 11.2 Job/Position Compliance Rules — ✅ mapping real, ❌ enforcement gaps
Job→credential mapping via Business Rule Engine (`GetJobCredentialRequirementsQueryHandler.cs`, rule category "Credentialing.RequiredForJob", action "RequireCredentialType"); `GetEmployeeCredentialComplianceQueryHandler.cs` cross-references, flags Missing/Expired.
⚠️ Only distinguishes Missing vs Expired — a Draft/PendingVerification credential reports as "Missing," not a distinct "Unverified" reason.
❌ **Configurable warning periods not truly configurable.** `GetExpiringCredentialsQuery` takes DaysAhead as caller param (default 90) — backend flexible, but no stored admin-manageable policy record per category/job for 90/60/30/7 tiers. Frontend `credential-list.page.ts` hardcodes `expiring(90, ...)` with no UI control to pick other windows — in practice only a single fixed 90-day view exists end-to-end.
❌ **No hard-block enforcement, no warning-vs-hard-block distinction.** Only real consumer, `RosterConflictDetector.cs`, explicitly documents its credential check as "informational" (Severity.Information) — never blocks roster publication. `SetEmployeeActiveCommandHandler` performs no credential-compliance check either. System can warn but nothing enforces a hard block.

## 11.3 Clinical Privileges — ✅ mostly, ⚠️ history granularity
`ClinicalPrivilege.cs` (catalog) properly separated from `PrivilegeHistory.cs` (actual grant: effective from/to, restrictions, conditions, status ledger via Suspend/Reinstate/Revoke/MarkExpired). `PrivilegeRequest`/`Approval`/`ApprovalStage` model governance before grant creation.
⚠️ History mutates IN PLACE per grant period — suspend→reinstate flips same row's Status back without leaving a distinct historical record of that suspension episode. Renewal creates new PrivilegeHistory row per new request (cross-grant history preserved), but within-grant status transitions are not append-only.
✅ **EMR/OR integration reference is real, not a stub**: `PhysicianClinicalStatusProvider.cs` implements `IPhysicianClinicalStatusProvider` — explicitly the real fulfilment of the spec's HIS/EMR integration example, exposing per-employee privilege status + active specialties for clinical-module consumption, while HR itself doesn't decide privilege approval logic.

## Summary of highest-priority gaps
1. No candidate→employee conversion (§9.4) — full re-keying required today.
2. No duplicate candidate detection (§9.2).
3. No mandatory-onboarding-gate on employee activation (§10.2).
4. No hard-block enforcement for invalid mandatory credentials — warning-only, hardcoded 90-day UI window (§11.2).
5. Requisition approval hard-coded in-entity rather than deferred to shared workflow engine — contradicts spec explicitly (§9.1).
6. "Withdrawn" application status absent from pipeline (§9.2).
