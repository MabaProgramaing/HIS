# Gap report: Employee Relations, Occ Health, Transitions, Documents, Offboarding (spec sections 22-26)

## HIGHEST-RISK: Occupational Health Privacy Boundary (22.2)
**⚠️ PARTIAL — missing the two-tier minimized/detailed split the spec requires.**
Entity design is privacy-conscious: `OccupationalHealthAssessment.cs` has NO clinical-diagnosis field — only `FitnessStatus` enum, `RestrictionDetails` (short admin text), dates. BUT access control is a SINGLE FLAT permission `hr:occupational-health:read/write` gating the ENTIRE record including RestrictionDetails — no separate minimized-status query/permission for general HR/managers vs detailed occupational-health-role. Anyone with the permission sees everything; without it, sees nothing (no degraded/masked view).
Compare to Disciplinary Cases, which DO implement the exact two-tier pattern the spec wants (`hr:disciplinary:case-notes:read` + `WithCaseNotesMasked()`) — proving the codebase HAS the pattern but didn't apply it here.
❌ **No audit trail on read** for occ-health/vaccination/exposure data (contrast: document downloads and disciplinary case-notes reads both call `auditService.RecordAsync`). Frontend renders fitnessStatus+restrictionDetails together unmasked. Vaccinations/exposure incidents have distinct permission codes but same flat/unaudited/unmasked pattern.

## HIGHEST-RISK: Transfer/Promotion History Preservation (24.2)
**✅ Strong — genuinely history-preserving, effective-dated, not an overwrite.**
`EmploymentAssignment.cs` is an explicit ledger (current = row with EffectiveTo==null; Close() never deletes). `TransferEmployeeCommandHandler`/`PromoteEmployeeCommandHandler` both close the current assignment then Open() a brand-new row — old row preserved forever; Employee.CurrentPositionId/ManagerId/Fte are a denormalized projection kept in lockstep. `AssignmentChangeType` covers 8 transfer natures + Promotion, matching spec 24.1 ~1:1. Position vacancy validated both ways. Promotion validates grade-level strictly increases, requires active contract, creates versioned contract supersede chain + optional linked CompensationChangeRequest.
❌ **Gap: credential/qualification/competency validation is ABSENT.** Grep across Transfer/Promotion handler/validator files found nothing — spec 24.2 explicitly requires this before allowing a position change; validators only check shape (non-empty IDs, FTE range), not eligibility.
✅ Downstream sync partial: `EmployeeTransferredDomainEvent`/`EmployeePositionChangedDomainEvent` raised and consumed by an integration-log handler; actual payroll-group/cost-center/SSO consumers not confirmed in this pass.

## 23.1-23.3 Employee Relations, Discipline, Grievances
- **23.1 ⚠️**: No single "EmployeeRelationsCase" entity — two specialized entities (`DisciplinaryCase`, `Grievance`), reasonable split, but `DisciplinaryCase` LACKS a `ConfidentialityLevel` field (unlike `Grievance`, which has one).
- **Strict role-based access ✅ (disciplinary notes)**: `hr:disciplinary:read` (shell) vs `hr:disciplinary:case-notes:read` (free-text fields) — real tiered permission + `WithCaseNotesMasked()` + audit event on every detailed read. **Best-implemented confidentiality control found in the whole review — should be the template applied to occupational health.**
- Grievances: distinct `hr:grievances:read/write` + anonymous filing support (`IsAnonymous`) — ✅.
- **23.2 ⚠️**: `DisciplinaryAction` has IssuedAt, SuspensionStart/EndDate (suspension-only), acknowledgement, full approval/appeal state machine — but NO generic effective-date/expiry-period fields for a Warning to "age out" of active status. No `ExpiresAt`/time-bounded query exists.
- **No destructive deletion ✅** — no delete method on DisciplinaryCase/Action, history append-only.
- **23.3 ✅**: Full Filed→UnderReview→Resolved/Escalated/Dismissed + post-outcome appeal in `Grievance.cs`; `GrievanceInvestigationNote` tracks investigation append-only.

## 24.1-24.2 Promotion/Transfer (see high-risk section above)
24.1 change types ✅ covered. 24.2 effective-dating/history/vacancy ✅ strong. Credential validation ❌ missing. Downstream event sync ✅ present as integration log, real consumer wiring not confirmed.

## 25.1-25.3 Documents, Certificates, Correspondence
- **25.1 ⚠️**: `DocumentType` enum covers NationalId/Passport/EducationalCertificate/ProfessionalLicense/MedicalReport/VaccinationRecord/BackgroundCheck/Contract/Photo/BankDetails/Receipt/CaseEvidence/IncidentEvidence/Other. Missing explicit: Training certificates, Performance documents, Payroll/tax documents, Offboarding/clearance documents (generic RelatedEntityType/Id linking exists but no dedicated type tag).
- **25.2 ✅ strong**: `EmployeeDocument`: DocumentType/IssueDate/ExpiryDate/Version+SupersedesDocumentId+IsCurrentVersion (version chain), VerificationStatus+VerifiedBy/At/Notes, ConfidentialityLevel(Public/Internal/Confidential/Restricted). Storage by reference only (StoragePath/Sha256Hash) — no binary blobs in DB. Downloads audited.
- **⚠️ Gap**: `ConfidentialityLevel` stored/returned in DTOs but NOT ENFORCED — a Restricted document is downloadable by anyone with the same flat `hr:documents:read` permission as a Public one. Malware scanning/content-type validation/retention-legal-hold not found in this pass.
- **25.3 ✅**: `LetterType` has EmploymentCertificate/SalaryCertificate/ExperienceCertificate + others. `GeneratedLetter` records LetterNumber/GeneratedBy/CreatedAt/SignedBy/SignedAt. Minor gap: `LetterTemplate` has no Version field (only IsActive) — spec's "template version" not tracked; no verification QR (spec marks this optional).

## 26.1-26.4 Offboarding, Clearance, End of Service
- **26.1 ⚠️**: `TerminationReason` has Resignation/Retirement/ContractExpiration/EmployerTermination/Death/EndOfTraining/EndOfSecondment. Missing "Transfer out of legal entity" and an "Other" catch-all.
- **26.2 ✅ strong**: `OffboardingCase` real state machine (Initiated→ManagerAcknowledged→HrReviewed→ClearanceInProgress→ClearanceComplete→FinalSettlementApproved→Closed) with notice/last-working-date/exit-interview/knowledge-transfer/experience-certificate as real fields/child entities.
- **Employee status only Terminated after gates ✅**: Confirmed — `ChangeStatus(Terminated)` only fires inside `Close()`, which requires Status==FinalSettlementApproved AND zero open clearances. Same handler closes the assignment period and terminates the contract as of LastWorkingDate — not an instant flip, no hard-delete.
- **26.3 ✅ strong — genuinely multi-department checkpoints, not a single terminate action.** `OffboardingClearanceArea`: AssetReturn/AccessRevocation/FinanceClearance/DepartmentClearance/LoanSettlement/LeaveSettlement + conditional Pharmacy/Laboratory/Library. Per-area rows Pending/Complete/Waived; CompleteClearanceStage/Close both refuse to advance while any clearance IsOpen. Matches spec 26.3 almost exactly, correctly avoids a generic cross-department workflow engine.
- **26.4 ✅ strong**: `FinalSettlementCalculator` computes prorated salary, leave encashment (per-type remaining balance × daily rate), pending validated overtime, EOS benefit/gratuity (via EndOfServicePolicy, tenure from OriginalHireDate minus ServiceBreak days), AND reconciles outstanding loans by subtracting full remaining EmployeeLoan balance from net payment. Bonuses/allowances/asset-liabilities honestly left at 0/null with documented reasons — intentional disclosed gap, not a bug.

## Summary of Priority Fixes
1. Occupational health: add masked/minimized DTO + separate permission tier (mirror disciplinary case-notes pattern already in codebase) + audit-on-read.
2. Add credential/qualification eligibility check to Transfer/Promotion handlers.
3. Add ExpiresAt/active-period tracking to DisciplinaryAction.
4. Add ConfidentialityLevel field to DisciplinaryCase; ENFORCE ConfidentialityLevel as an actual access gate on document downloads (currently stored but unused).
