using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<AppUser> AppUsers { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<Role> Roles { get; }

    DbSet<Permission> Permissions { get; }

    DbSet<AuditEvent> AuditEvents { get; }

    DbSet<AuditLog> AuditLogs { get; }

    DbSet<DocumentSequence> DocumentSequences { get; }

    DbSet<MfaRecoveryCode> MfaRecoveryCodes { get; }

    DbSet<WebAuthnCredential> WebAuthnCredentials { get; }

    DbSet<Session> Sessions { get; }

    DbSet<Item> Items { get; }

    DbSet<ItemCategory> ItemCategories { get; }

    DbSet<ItemTag> ItemTags { get; }

    DbSet<UnitOfMeasure> UnitsOfMeasure { get; }

    DbSet<Warehouse> Warehouses { get; }

    DbSet<WarehouseLocation> WarehouseLocations { get; }

    DbSet<InventoryTransaction> InventoryTransactions { get; }

    DbSet<Supplier> Suppliers { get; }

    DbSet<PurchaseOrder> PurchaseOrders { get; }

    DbSet<PurchaseOrderLine> PurchaseOrderLines { get; }

    DbSet<GoodsReceipt> GoodsReceipts { get; }

    DbSet<GoodsReceiptLine> GoodsReceiptLines { get; }

    DbSet<WarehouseTransfer> WarehouseTransfers { get; }

    DbSet<WarehouseTransferLine> WarehouseTransferLines { get; }

    DbSet<CycleCount> CycleCounts { get; }

    DbSet<CycleCountLine> CycleCountLines { get; }

    DbSet<Patient> Patients { get; }

    DbSet<Encounter> Encounters { get; }

    DbSet<Problem> Problems { get; }

    DbSet<Diagnosis> Diagnoses { get; }

    DbSet<PastMedicalHistoryEntry> PastMedicalHistoryEntries { get; }

    DbSet<FamilyHistoryEntry> FamilyHistoryEntries { get; }

    DbSet<SocialHistoryEntry> SocialHistoryEntries { get; }

    DbSet<ClinicalTimelineEvent> ClinicalTimelineEvents { get; }

    DbSet<AnatomicalStructure> AnatomicalStructures { get; }

    DbSet<AnatomicalFinding> AnatomicalFindings { get; }

    DbSet<AnatomicalAnnotation> AnatomicalAnnotations { get; }

    DbSet<ClinicalNoteTemplate> ClinicalNoteTemplates { get; }

    DbSet<ClinicalNoteTemplateVersion> ClinicalNoteTemplateVersions { get; }

    DbSet<ClinicalNote> ClinicalNotes { get; }

    DbSet<ClinicalNoteAmendment> ClinicalNoteAmendments { get; }

    DbSet<Allergy> Allergies { get; }

    DbSet<VitalSigns> VitalSigns { get; }

    DbSet<Assessment> Assessments { get; }

    DbSet<ClinicalOrder> ClinicalOrders { get; }

    DbSet<LaboratoryResult> LaboratoryResults { get; }

    DbSet<ImagingStudy> ImagingStudies { get; }

    DbSet<PathologyReport> PathologyReports { get; }

    DbSet<PathologyReportAmendment> PathologyReportAmendments { get; }

    DbSet<MedicationOrder> MedicationOrders { get; }

    DbSet<MedicationReconciliation> MedicationReconciliations { get; }

    DbSet<CarePlan> CarePlans { get; }

    DbSet<IntakeOutputRecord> IntakeOutputRecords { get; }

    DbSet<WoundAssessment> WoundAssessments { get; }

    DbSet<Referral> Referrals { get; }

    DbSet<Consultation> Consultations { get; }

    DbSet<ClinicalDocument> ClinicalDocuments { get; }

    DbSet<PregnancyRecord> PregnancyRecords { get; }

    DbSet<ClinicalAlert> ClinicalAlerts { get; }

    DbSet<Organization> Organizations { get; }

    DbSet<Facility> Facilities { get; }

    DbSet<OrgUnit> OrgUnits { get; }

    DbSet<CostCenter> CostCenters { get; }

    DbSet<JobFamily> JobFamilies { get; }

    DbSet<JobGrade> JobGrades { get; }

    DbSet<Job> Jobs { get; }

    DbSet<WorkforceEstablishment> WorkforceEstablishments { get; }

    DbSet<Position> Positions { get; }

    DbSet<Employee> Employees { get; }

    DbSet<EmploymentAssignment> EmploymentAssignments { get; }

    DbSet<EmploymentContract> EmploymentContracts { get; }

    DbSet<OnboardingTemplate> OnboardingTemplates { get; }

    DbSet<OnboardingTemplateTask> OnboardingTemplateTasks { get; }

    DbSet<OnboardingInstance> OnboardingInstances { get; }

    DbSet<OnboardingTaskInstance> OnboardingTaskInstances { get; }

    DbSet<ProbationRecord> ProbationRecords { get; }

    DbSet<ProbationReview> ProbationReviews { get; }

    DbSet<EmployeeDocument> EmployeeDocuments { get; }

    DbSet<LetterTemplate> LetterTemplates { get; }

    DbSet<GeneratedLetter> GeneratedLetters { get; }

    DbSet<RecruitmentRequisition> RecruitmentRequisitions { get; }

    DbSet<RequisitionApproval> RequisitionApprovals { get; }

    DbSet<Candidate> Candidates { get; }

    DbSet<CandidateEducation> CandidateEducations { get; }

    DbSet<CandidateEmploymentHistory> CandidateEmploymentHistories { get; }

    DbSet<CandidateDocument> CandidateDocuments { get; }

    DbSet<JobApplication> JobApplications { get; }

    DbSet<ApplicationStageHistory> ApplicationStageHistories { get; }

    DbSet<Interview> Interviews { get; }

    DbSet<InterviewPanelMember> InterviewPanelMembers { get; }

    DbSet<InterviewScorecard> InterviewScorecards { get; }

    DbSet<Offer> Offers { get; }

    DbSet<PreEmploymentCheck> PreEmploymentChecks { get; }

    DbSet<Credential> Credentials { get; }

    DbSet<CredentialVerification> CredentialVerifications { get; }

    DbSet<ClinicalPrivilege> ClinicalPrivileges { get; }

    DbSet<PrivilegeRequest> PrivilegeRequests { get; }

    DbSet<PrivilegeApproval> PrivilegeApprovals { get; }

    DbSet<PrivilegeHistory> PrivilegeHistories { get; }

    DbSet<OppeEvaluation> OppeEvaluations { get; }

    DbSet<FppeEvaluation> FppeEvaluations { get; }

    DbSet<JobDescription> JobDescriptions { get; }

    DbSet<JobDescriptionAcknowledgement> JobDescriptionAcknowledgements { get; }

    DbSet<Competency> Competencies { get; }

    DbSet<PositionCompetency> PositionCompetencies { get; }

    DbSet<EmployeeCompetency> EmployeeCompetencies { get; }

    DbSet<CompetencyAssessment> CompetencyAssessments { get; }

    DbSet<Shift> Shifts { get; }

    DbSet<EmployeeShiftAssignment> EmployeeShiftAssignments { get; }

    DbSet<RawAttendanceTransaction> RawAttendanceTransactions { get; }

    DbSet<AttendanceRecord> AttendanceRecords { get; }

    DbSet<PublicHoliday> PublicHolidays { get; }

    DbSet<BiometricDevice> BiometricDevices { get; }

    DbSet<AttendanceAdjustmentRequest> AttendanceAdjustmentRequests { get; }

    DbSet<AttendanceAdjustmentApproval> AttendanceAdjustmentApprovals { get; }

    DbSet<RosterRequirement> RosterRequirements { get; }

    DbSet<RosterPeriod> RosterPeriods { get; }

    DbSet<RosterEntry> RosterEntries { get; }

    DbSet<RosterEntryChangeLog> RosterEntryChangeLogs { get; }

    DbSet<RosterConflict> RosterConflicts { get; }

    DbSet<ShiftSwapRequest> ShiftSwapRequests { get; }

    DbSet<OnCallAssignment> OnCallAssignments { get; }

    DbSet<OnCallActivation> OnCallActivations { get; }

    DbSet<CallBackEvent> CallBackEvents { get; }

    DbSet<OvertimeRequest> OvertimeRequests { get; }

    DbSet<LeaveType> LeaveTypes { get; }

    DbSet<LeavePolicy> LeavePolicies { get; }

    DbSet<LeaveBalance> LeaveBalances { get; }

    DbSet<LeaveLedgerEntry> LeaveLedgerEntries { get; }

    DbSet<LeaveRequest> LeaveRequests { get; }

    DbSet<LeaveRequestApproval> LeaveRequestApprovals { get; }

    DbSet<AbsenceRecord> AbsenceRecords { get; }

    DbSet<PayrollComponent> PayrollComponents { get; }

    DbSet<PayrollRun> PayrollRuns { get; }

    DbSet<PayrollRunApproval> PayrollRunApprovals { get; }

    DbSet<Payslip> Payslips { get; }

    DbSet<PayslipLine> PayslipLines { get; }

    DbSet<PayrollBankBatch> PayrollBankBatches { get; }

    DbSet<PayrollBankPaymentLine> PayrollBankPaymentLines { get; }

    DbSet<PayrollAccountMapping> PayrollAccountMappings { get; }

    DbSet<PayrollJournalEntry> PayrollJournalEntries { get; }

    DbSet<PayrollJournalLine> PayrollJournalLines { get; }

    DbSet<SalaryBand> SalaryBands { get; }

    DbSet<SalaryStep> SalarySteps { get; }

    DbSet<CompensationChangeRequest> CompensationChangeRequests { get; }

    DbSet<CompensationChangeRequestApproval> CompensationChangeRequestApprovals { get; }

    DbSet<EmployeeDependent> EmployeeDependents { get; }

    DbSet<BenefitPlan> BenefitPlans { get; }

    DbSet<BenefitEnrollment> BenefitEnrollments { get; }

    DbSet<InsuranceProvider> InsuranceProviders { get; }

    DbSet<InsurancePlan> InsurancePlans { get; }

    DbSet<InsuranceEnrollment> InsuranceEnrollments { get; }

    DbSet<InsuranceEnrollmentDependent> InsuranceEnrollmentDependents { get; }

    DbSet<EmployeeLoan> EmployeeLoans { get; }

    DbSet<ExpenseClaim> ExpenseClaims { get; }

    DbSet<ExpenseClaimLine> ExpenseClaimLines { get; }

    DbSet<ExpenseClaimApproval> ExpenseClaimApprovals { get; }

    DbSet<PerformanceReviewCycle> PerformanceReviewCycles { get; }

    DbSet<PerformanceReview> PerformanceReviews { get; }

    DbSet<PerformanceGoal> PerformanceGoals { get; }

    DbSet<GoalProgressUpdate> GoalProgressUpdates { get; }

    DbSet<CalibrationSession> CalibrationSessions { get; }

    DbSet<CalibrationAdjustment> CalibrationAdjustments { get; }

    DbSet<PerformanceImprovementPlan> PerformanceImprovementPlans { get; }

    DbSet<PipObjective> PipObjectives { get; }

    DbSet<TrainingCourse> TrainingCourses { get; }

    DbSet<TrainingSession> TrainingSessions { get; }

    DbSet<TrainingEnrollment> TrainingEnrollments { get; }

    DbSet<CareerDevelopmentPlan> CareerDevelopmentPlans { get; }

    DbSet<DevelopmentActivity> DevelopmentActivities { get; }

    DbSet<SuccessionPlan> SuccessionPlans { get; }

    DbSet<SuccessionCandidate> SuccessionCandidates { get; }

    DbSet<DisciplinaryCase> DisciplinaryCases { get; }

    DbSet<DisciplinaryAction> DisciplinaryActions { get; }

    DbSet<Grievance> Grievances { get; }

    DbSet<GrievanceInvestigationNote> GrievanceInvestigationNotes { get; }

    DbSet<OccupationalHealthAssessment> OccupationalHealthAssessments { get; }

    DbSet<VaccinationRecord> VaccinationRecords { get; }

    DbSet<ExposureIncident> ExposureIncidents { get; }

    DbSet<ExposureFollowUpTest> ExposureFollowUpTests { get; }

    DbSet<SafetyIncident> SafetyIncidents { get; }

    DbSet<WorkflowDefinition> WorkflowDefinitions { get; }

    DbSet<WorkflowDefinitionVersion> WorkflowDefinitionVersions { get; }

    DbSet<WorkflowInstance> WorkflowInstances { get; }

    DbSet<WorkflowStepInstance> WorkflowStepInstances { get; }

    DbSet<WorkflowTask> WorkflowTasks { get; }

    DbSet<WorkflowApprovalDecision> WorkflowApprovalDecisions { get; }

    DbSet<WorkflowAuditEvent> WorkflowAuditEvents { get; }

    DbSet<WorkflowNotification> WorkflowNotifications { get; }

    DbSet<WorkflowTimer> WorkflowTimers { get; }

    DbSet<WorkflowTaskComment> WorkflowTaskComments { get; }

    DbSet<WorkflowDelegation> WorkflowDelegations { get; }

    DbSet<WorkflowNotificationTemplate> WorkflowNotificationTemplates { get; }

    DbSet<WorkflowNotificationTemplateVersion> WorkflowNotificationTemplateVersions { get; }

    DbSet<WorkflowNotificationDelivery> WorkflowNotificationDeliveries { get; }

    DbSet<WorkflowNotificationPreference> WorkflowNotificationPreferences { get; }

    DbSet<WorkflowEntityType> WorkflowEntityTypes { get; }

    DbSet<ClinicalCatalog> ClinicalCatalogs { get; }

    DbSet<ClinicalCatalogItem> ClinicalCatalogItems { get; }

    DbSet<DiagnosisDefinition> DiagnosisDefinitions { get; }

    DbSet<MedicationDefinition> MedicationDefinitions { get; }

    DbSet<ProcedureDefinition> ProcedureDefinitions { get; }

    DbSet<LabTestDefinition> LabTestDefinitions { get; }

    DbSet<RadiologyStudyDefinition> RadiologyStudyDefinitions { get; }

    DbSet<Ward> Wards { get; }

    DbSet<Room> Rooms { get; }

    DbSet<Bed> Beds { get; }

    DbSet<Admission> Admissions { get; }

    DbSet<AdmissionTransfer> AdmissionTransfers { get; }

    DbSet<MedicationAdministration> MedicationAdministrations { get; }

    DbSet<ProcedureRecord> ProcedureRecords { get; }

    DbSet<Immunization> Immunizations { get; }

    DbSet<PatientDevice> PatientDevices { get; }

    DbSet<PatientConsent> PatientConsents { get; }

    DbSet<FollowUp> FollowUps { get; }

    DbSet<DischargeSummary> DischargeSummaries { get; }

    DbSet<TriageAssessment> TriageAssessments { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
