using System.Reflection;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.FacilityLayout;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GreenLand.Persistence;

public sealed class ApplicationDbContext : DbContext, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options) => ChildInsertGuard.Watch(this);

    /// <summary>
    /// Records every entity that enters tracking already Modified without having been read, so
    /// <see cref="ChildInsertGuardInterceptor"/> can refuse the save (HIS-104). It lives on the
    /// context rather than in the interceptor because the evidence -- "nothing ever read this row" --
    /// exists only at the moment of tracking; by SavingChanges every Modified entry looks alike.
    /// </summary>
    public ChildInsertGuard ChildInsertGuard { get; } = new();

    public DbSet<AppUser> AppUsers => Set<AppUser>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<DocumentSequence> DocumentSequences => Set<DocumentSequence>();

    public DbSet<MfaRecoveryCode> MfaRecoveryCodes => Set<MfaRecoveryCode>();

    public DbSet<WebAuthnCredential> WebAuthnCredentials => Set<WebAuthnCredential>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<Item> Items => Set<Item>();

    public DbSet<ItemCategory> ItemCategories => Set<ItemCategory>();

    public DbSet<ItemTag> ItemTags => Set<ItemTag>();

    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<WarehouseLocation> WarehouseLocations => Set<WarehouseLocation>();

    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    public DbSet<GreenLand.Domain.Entities.Inventory.Supplier> Suppliers => Set<GreenLand.Domain.Entities.Inventory.Supplier>();

    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();

    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();

    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();

    public DbSet<ReceiptDiscrepancy> ReceiptDiscrepancies => Set<ReceiptDiscrepancy>();

    public DbSet<QualityInspection> QualityInspections => Set<QualityInspection>();

    public DbSet<QualityInspectionLine> QualityInspectionLines => Set<QualityInspectionLine>();

    public DbSet<SupplierReturn> SupplierReturns => Set<SupplierReturn>();

    public DbSet<SupplierReturnLine> SupplierReturnLines => Set<SupplierReturnLine>();

    public DbSet<PurchaseInvoiceReference> PurchaseInvoiceReferences => Set<PurchaseInvoiceReference>();

    public DbSet<StockReservation> StockReservations => Set<StockReservation>();

    public DbSet<DepartmentRequisition> DepartmentRequisitions => Set<DepartmentRequisition>();

    public DbSet<DepartmentRequisitionLine> DepartmentRequisitionLines => Set<DepartmentRequisitionLine>();

    public DbSet<PickList> PickLists => Set<PickList>();

    public DbSet<PickLine> PickLines => Set<PickLine>();

    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();

    public DbSet<StockTransferLine> StockTransferLines => Set<StockTransferLine>();

    public DbSet<PickingStrategyPolicy> PickingStrategyPolicies => Set<PickingStrategyPolicy>();

    public DbSet<ProcedureTemplate> ProcedureTemplates => Set<ProcedureTemplate>();

    public DbSet<ProcedureTemplateVersion> ProcedureTemplateVersions => Set<ProcedureTemplateVersion>();

    public DbSet<ProcedureBomLine> ProcedureBomLines => Set<ProcedureBomLine>();

    public DbSet<LogicalKit> LogicalKits => Set<LogicalKit>();

    public DbSet<KitComponent> KitComponents => Set<KitComponent>();

    public DbSet<PatientConsumption> PatientConsumptions => Set<PatientConsumption>();

    public DbSet<ReturnTransaction> ReturnTransactions => Set<ReturnTransaction>();
    public DbSet<DisposalRequest> DisposalRequests => Set<DisposalRequest>();

    public DbSet<ProductRecall> ProductRecalls => Set<ProductRecall>();

    public DbSet<ProductRecallLot> ProductRecallLots => Set<ProductRecallLot>();

    public DbSet<ConsignmentAgreement> ConsignmentAgreements => Set<ConsignmentAgreement>();

    public DbSet<ConsignmentAgreementLine> ConsignmentAgreementLines => Set<ConsignmentAgreementLine>();

    public DbSet<ConsignmentConsumption> ConsignmentConsumptions => Set<ConsignmentConsumption>();

    public DbSet<StockParLevel> StockParLevels => Set<StockParLevel>();

    public DbSet<KanbanBin> KanbanBins => Set<KanbanBin>();

    public DbSet<ItemClassification> ItemClassifications => Set<ItemClassification>();

    public DbSet<ItemBarcode> ItemBarcodes => Set<ItemBarcode>();

    public DbSet<EquipmentUnit> EquipmentUnits => Set<EquipmentUnit>();

    public DbSet<EquipmentAssignment> EquipmentAssignments => Set<EquipmentAssignment>();

    public DbSet<LabelTemplate> LabelTemplates => Set<LabelTemplate>();

    public DbSet<TemperatureReading> TemperatureReadings => Set<TemperatureReading>();

    public DbSet<TemperatureExcursion> TemperatureExcursions => Set<TemperatureExcursion>();

    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();

    public DbSet<WarehouseTransfer> WarehouseTransfers => Set<WarehouseTransfer>();

    public DbSet<WarehouseTransferLine> WarehouseTransferLines => Set<WarehouseTransferLine>();

    public DbSet<CycleCount> CycleCounts => Set<CycleCount>();

    public DbSet<CycleCountLine> CycleCountLines => Set<CycleCountLine>();

    public DbSet<Manufacturer> Manufacturers => Set<Manufacturer>();

    public DbSet<SupplierItem> SupplierItems => Set<SupplierItem>();

    public DbSet<ItemUnitConversion> ItemUnitConversions => Set<ItemUnitConversion>();

    public DbSet<PurchaseRequisition> PurchaseRequisitions => Set<PurchaseRequisition>();

    public DbSet<PurchaseRequisitionLine> PurchaseRequisitionLines => Set<PurchaseRequisitionLine>();

    public DbSet<RequestForQuotation> RequestsForQuotation => Set<RequestForQuotation>();

    public DbSet<RfqLine> RfqLines => Set<RfqLine>();

    public DbSet<RfqSupplierInvitation> RfqSupplierInvitations => Set<RfqSupplierInvitation>();

    public DbSet<SupplierQuotation> SupplierQuotations => Set<SupplierQuotation>();

    public DbSet<SupplierQuotationLine> SupplierQuotationLines => Set<SupplierQuotationLine>();

    public DbSet<PurchaseOrderDeliverySchedule> PurchaseOrderDeliverySchedules => Set<PurchaseOrderDeliverySchedule>();

    public DbSet<PurchaseOrderAmendment> PurchaseOrderAmendments => Set<PurchaseOrderAmendment>();

    public DbSet<SupplierConfirmation> SupplierConfirmations => Set<SupplierConfirmation>();

    public DbSet<SupplierConfirmationLine> SupplierConfirmationLines => Set<SupplierConfirmationLine>();

    public DbSet<StockLot> StockLots => Set<StockLot>();

    public DbSet<StockSerial> StockSerials => Set<StockSerial>();

    public DbSet<StockBalance> StockBalances => Set<StockBalance>();

    public DbSet<ItemCostState> ItemCostStates => Set<ItemCostState>();

    public DbSet<InventoryPostingAccountMap> InventoryPostingAccountMaps => Set<InventoryPostingAccountMap>();

    public DbSet<DocumentNumberPolicy> DocumentNumberPolicies => Set<DocumentNumberPolicy>();

    public DbSet<InventoryAlertRule> InventoryAlertRules => Set<InventoryAlertRule>();

    public DbSet<InventoryCostLayer> InventoryCostLayers => Set<InventoryCostLayer>();

    public DbSet<InventoryCostingPolicy> InventoryCostingPolicies => Set<InventoryCostingPolicy>();

    public DbSet<ReceiptTolerancePolicy> ReceiptTolerancePolicies => Set<ReceiptTolerancePolicy>();

    public DbSet<RfidTag> RfidTags => Set<RfidTag>();

    public DbSet<RfidRead> RfidReads => Set<RfidRead>();

    public DbSet<AdvanceShippingNotice> AdvanceShippingNotices => Set<AdvanceShippingNotice>();

    public DbSet<AdvanceShippingNoticeLine> AdvanceShippingNoticeLines => Set<AdvanceShippingNoticeLine>();

    public DbSet<SupplierContract> SupplierContracts => Set<SupplierContract>();

    public DbSet<SupplierContractLine> SupplierContractLines => Set<SupplierContractLine>();

    public DbSet<SupplierContractVolumeBreak> SupplierContractVolumeBreaks => Set<SupplierContractVolumeBreak>();

    public DbSet<ReplenishmentSuggestion> ReplenishmentSuggestions => Set<ReplenishmentSuggestion>();

    public DbSet<InventoryAdjustment> InventoryAdjustments => Set<InventoryAdjustment>();

    public DbSet<InventoryAdjustmentLine> InventoryAdjustmentLines => Set<InventoryAdjustmentLine>();

    public DbSet<ExternalProcessReference> ExternalProcessReferences => Set<ExternalProcessReference>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<ClientApplication> ClientApplications => Set<ClientApplication>();

    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();

    public DbSet<IntegrationAuditEntry> IntegrationAuditEntries => Set<IntegrationAuditEntry>();

    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();

    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();

    public DbSet<BillingNotification> BillingNotifications => Set<BillingNotification>();

    public DbSet<BillingNotificationPreference> BillingNotificationPreferences => Set<BillingNotificationPreference>();

    public DbSet<BillingNotificationProfile> BillingNotificationProfiles => Set<BillingNotificationProfile>();

    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public DbSet<Patient> Patients => Set<Patient>();

    public DbSet<Encounter> Encounters => Set<Encounter>();

    public DbSet<Problem> Problems => Set<Problem>();

    public DbSet<Diagnosis> Diagnoses => Set<Diagnosis>();

    public DbSet<PastMedicalHistoryEntry> PastMedicalHistoryEntries => Set<PastMedicalHistoryEntry>();

    public DbSet<FamilyHistoryEntry> FamilyHistoryEntries => Set<FamilyHistoryEntry>();

    public DbSet<SocialHistoryEntry> SocialHistoryEntries => Set<SocialHistoryEntry>();

    public DbSet<ClinicalTimelineEvent> ClinicalTimelineEvents => Set<ClinicalTimelineEvent>();

    public DbSet<AnatomicalStructure> AnatomicalStructures => Set<AnatomicalStructure>();

    public DbSet<AnatomicalFinding> AnatomicalFindings => Set<AnatomicalFinding>();

    public DbSet<AnatomicalAnnotation> AnatomicalAnnotations => Set<AnatomicalAnnotation>();

    public DbSet<ClinicalNoteTemplate> ClinicalNoteTemplates => Set<ClinicalNoteTemplate>();

    public DbSet<ClinicalNoteTemplateVersion> ClinicalNoteTemplateVersions => Set<ClinicalNoteTemplateVersion>();

    public DbSet<ClinicalNote> ClinicalNotes => Set<ClinicalNote>();

    public DbSet<ClinicalNoteAmendment> ClinicalNoteAmendments => Set<ClinicalNoteAmendment>();

    public DbSet<Allergy> Allergies => Set<Allergy>();

    public DbSet<VitalSigns> VitalSigns => Set<VitalSigns>();

    public DbSet<Assessment> Assessments => Set<Assessment>();

    public DbSet<ClinicalOrder> ClinicalOrders => Set<ClinicalOrder>();

    public DbSet<LaboratoryResult> LaboratoryResults => Set<LaboratoryResult>();

    public DbSet<ImagingStudy> ImagingStudies => Set<ImagingStudy>();

    public DbSet<PathologyReport> PathologyReports => Set<PathologyReport>();

    public DbSet<PathologyReportAmendment> PathologyReportAmendments => Set<PathologyReportAmendment>();

    public DbSet<MedicationOrder> MedicationOrders => Set<MedicationOrder>();

    public DbSet<MedicationReconciliation> MedicationReconciliations => Set<MedicationReconciliation>();

    public DbSet<CarePlan> CarePlans => Set<CarePlan>();

    public DbSet<IntakeOutputRecord> IntakeOutputRecords => Set<IntakeOutputRecord>();

    public DbSet<WoundAssessment> WoundAssessments => Set<WoundAssessment>();

    public DbSet<Referral> Referrals => Set<Referral>();

    public DbSet<Consultation> Consultations => Set<Consultation>();

    public DbSet<ClinicalDocument> ClinicalDocuments => Set<ClinicalDocument>();

    public DbSet<PregnancyRecord> PregnancyRecords => Set<PregnancyRecord>();

    public DbSet<ClinicalAlert> ClinicalAlerts => Set<ClinicalAlert>();

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<Facility> Facilities => Set<Facility>();

    public DbSet<OrgUnit> OrgUnits => Set<OrgUnit>();

    public DbSet<OrgUnitParentHistory> OrgUnitParentHistories => Set<OrgUnitParentHistory>();

    public DbSet<GreenLand.Domain.Entities.Hr.CostCenter> CostCenters => Set<GreenLand.Domain.Entities.Hr.CostCenter>();

    public DbSet<JobFamily> JobFamilies => Set<JobFamily>();

    public DbSet<JobGrade> JobGrades => Set<JobGrade>();

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<WorkforceEstablishment> WorkforceEstablishments => Set<WorkforceEstablishment>();

    public DbSet<Position> Positions => Set<Position>();

    public DbSet<GreenLand.Domain.Entities.Hr.Employee> Employees => Set<GreenLand.Domain.Entities.Hr.Employee>();

    public DbSet<EmploymentAssignment> EmploymentAssignments => Set<EmploymentAssignment>();

    public DbSet<EmploymentContract> EmploymentContracts => Set<EmploymentContract>();

    public DbSet<OnboardingTemplate> OnboardingTemplates => Set<OnboardingTemplate>();

    public DbSet<OnboardingTemplateTask> OnboardingTemplateTasks => Set<OnboardingTemplateTask>();

    public DbSet<OnboardingInstance> OnboardingInstances => Set<OnboardingInstance>();

    public DbSet<OnboardingTaskInstance> OnboardingTaskInstances => Set<OnboardingTaskInstance>();

    public DbSet<ProbationRecord> ProbationRecords => Set<ProbationRecord>();

    public DbSet<ProbationReview> ProbationReviews => Set<ProbationReview>();

    public DbSet<EmployeeDocument> EmployeeDocuments => Set<EmployeeDocument>();

    public DbSet<LetterTemplate> LetterTemplates => Set<LetterTemplate>();

    public DbSet<GeneratedLetter> GeneratedLetters => Set<GeneratedLetter>();

    public DbSet<RecruitmentRequisition> RecruitmentRequisitions => Set<RecruitmentRequisition>();

    public DbSet<RequisitionApproval> RequisitionApprovals => Set<RequisitionApproval>();

    public DbSet<Candidate> Candidates => Set<Candidate>();

    public DbSet<CandidateEducation> CandidateEducations => Set<CandidateEducation>();

    public DbSet<CandidateEmploymentHistory> CandidateEmploymentHistories => Set<CandidateEmploymentHistory>();

    public DbSet<CandidateDocument> CandidateDocuments => Set<CandidateDocument>();

    public DbSet<PolicyDocument> PolicyDocuments => Set<PolicyDocument>();

    public DbSet<JobApplication> JobApplications => Set<JobApplication>();

    public DbSet<ApplicationStageHistory> ApplicationStageHistories => Set<ApplicationStageHistory>();

    public DbSet<Interview> Interviews => Set<Interview>();

    public DbSet<InterviewPanelMember> InterviewPanelMembers => Set<InterviewPanelMember>();

    public DbSet<InterviewScorecard> InterviewScorecards => Set<InterviewScorecard>();

    public DbSet<Offer> Offers => Set<Offer>();

    public DbSet<PreEmploymentCheck> PreEmploymentChecks => Set<PreEmploymentCheck>();

    public DbSet<Credential> Credentials => Set<Credential>();

    public DbSet<CredentialVerification> CredentialVerifications => Set<CredentialVerification>();

    public DbSet<ClinicalPrivilege> ClinicalPrivileges => Set<ClinicalPrivilege>();

    public DbSet<PrivilegeRequest> PrivilegeRequests => Set<PrivilegeRequest>();

    public DbSet<PrivilegeApproval> PrivilegeApprovals => Set<PrivilegeApproval>();

    public DbSet<PrivilegeHistory> PrivilegeHistories => Set<PrivilegeHistory>();

    public DbSet<OppeEvaluation> OppeEvaluations => Set<OppeEvaluation>();

    public DbSet<FppeEvaluation> FppeEvaluations => Set<FppeEvaluation>();

    public DbSet<JobDescription> JobDescriptions => Set<JobDescription>();

    public DbSet<JobDescriptionAcknowledgement> JobDescriptionAcknowledgements => Set<JobDescriptionAcknowledgement>();

    public DbSet<Competency> Competencies => Set<Competency>();

    public DbSet<PositionCompetency> PositionCompetencies => Set<PositionCompetency>();

    public DbSet<EmployeeCompetency> EmployeeCompetencies => Set<EmployeeCompetency>();

    public DbSet<CompetencyAssessment> CompetencyAssessments => Set<CompetencyAssessment>();

    public DbSet<Shift> Shifts => Set<Shift>();

    public DbSet<EmployeeShiftAssignment> EmployeeShiftAssignments => Set<EmployeeShiftAssignment>();

    public DbSet<RawAttendanceTransaction> RawAttendanceTransactions => Set<RawAttendanceTransaction>();

    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();

    public DbSet<AttendancePeriod> AttendancePeriods => Set<AttendancePeriod>();

    public DbSet<SkippedAttendanceRecalculation> SkippedAttendanceRecalculations => Set<SkippedAttendanceRecalculation>();

    public DbSet<PublicHoliday> PublicHolidays => Set<PublicHoliday>();

    public DbSet<BiometricDevice> BiometricDevices => Set<BiometricDevice>();

    public DbSet<AttendanceAdjustmentRequest> AttendanceAdjustmentRequests => Set<AttendanceAdjustmentRequest>();

    public DbSet<AttendanceAdjustmentApproval> AttendanceAdjustmentApprovals => Set<AttendanceAdjustmentApproval>();

    public DbSet<RosterRequirement> RosterRequirements => Set<RosterRequirement>();

    public DbSet<RosterPeriod> RosterPeriods => Set<RosterPeriod>();

    public DbSet<RosterEntry> RosterEntries => Set<RosterEntry>();

    public DbSet<RosterEntryChangeLog> RosterEntryChangeLogs => Set<RosterEntryChangeLog>();

    public DbSet<RosterConflict> RosterConflicts => Set<RosterConflict>();

    public DbSet<ShiftSwapRequest> ShiftSwapRequests => Set<ShiftSwapRequest>();

    public DbSet<OnCallAssignment> OnCallAssignments => Set<OnCallAssignment>();

    public DbSet<OnCallActivation> OnCallActivations => Set<OnCallActivation>();

    public DbSet<CallBackEvent> CallBackEvents => Set<CallBackEvent>();

    public DbSet<OvertimeRequest> OvertimeRequests => Set<OvertimeRequest>();

    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();

    public DbSet<HrRequestType> HrRequestTypes => Set<HrRequestType>();

    public DbSet<LeavePolicy> LeavePolicies => Set<LeavePolicy>();

    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();

    public DbSet<LeaveLedgerEntry> LeaveLedgerEntries => Set<LeaveLedgerEntry>();

    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();

    public DbSet<LeaveRequestApproval> LeaveRequestApprovals => Set<LeaveRequestApproval>();

    public DbSet<AbsenceRecord> AbsenceRecords => Set<AbsenceRecord>();

    public DbSet<PayrollComponent> PayrollComponents => Set<PayrollComponent>();

    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();

    public DbSet<PayrollRunApproval> PayrollRunApprovals => Set<PayrollRunApproval>();

    public DbSet<Payslip> Payslips => Set<Payslip>();

    public DbSet<PayslipLine> PayslipLines => Set<PayslipLine>();

    public DbSet<PayrollBankBatch> PayrollBankBatches => Set<PayrollBankBatch>();

    public DbSet<PayrollBankPaymentLine> PayrollBankPaymentLines => Set<PayrollBankPaymentLine>();

    public DbSet<PayrollAccountMapping> PayrollAccountMappings => Set<PayrollAccountMapping>();

    public DbSet<PayrollJournalEntry> PayrollJournalEntries => Set<PayrollJournalEntry>();

    public DbSet<PayrollJournalLine> PayrollJournalLines => Set<PayrollJournalLine>();

    public DbSet<SalaryBand> SalaryBands => Set<SalaryBand>();

    public DbSet<SalaryStep> SalarySteps => Set<SalaryStep>();

    public DbSet<CompensationChangeRequest> CompensationChangeRequests => Set<CompensationChangeRequest>();

    public DbSet<EmployeeDependent> EmployeeDependents => Set<EmployeeDependent>();

    public DbSet<BenefitPlan> BenefitPlans => Set<BenefitPlan>();

    public DbSet<BenefitEnrollment> BenefitEnrollments => Set<BenefitEnrollment>();

    public DbSet<InsuranceProvider> InsuranceProviders => Set<InsuranceProvider>();

    public DbSet<InsurancePlan> InsurancePlans => Set<InsurancePlan>();

    public DbSet<InsuranceEnrollment> InsuranceEnrollments => Set<InsuranceEnrollment>();

    public DbSet<InsuranceEnrollmentDependent> InsuranceEnrollmentDependents => Set<InsuranceEnrollmentDependent>();

    public DbSet<EmployeeLoan> EmployeeLoans => Set<EmployeeLoan>();

    public DbSet<LoanLedgerEntry> LoanLedgerEntries => Set<LoanLedgerEntry>();

    public DbSet<ExpenseClaim> ExpenseClaims => Set<ExpenseClaim>();

    public DbSet<ExpenseClaimLine> ExpenseClaimLines => Set<ExpenseClaimLine>();

    public DbSet<ExpenseClaimApproval> ExpenseClaimApprovals => Set<ExpenseClaimApproval>();

    public DbSet<PerformanceReviewCycle> PerformanceReviewCycles => Set<PerformanceReviewCycle>();

    public DbSet<PerformanceReview> PerformanceReviews => Set<PerformanceReview>();

    public DbSet<PerformanceGoal> PerformanceGoals => Set<PerformanceGoal>();

    public DbSet<GoalProgressUpdate> GoalProgressUpdates => Set<GoalProgressUpdate>();

    public DbSet<CalibrationSession> CalibrationSessions => Set<CalibrationSession>();

    public DbSet<CalibrationAdjustment> CalibrationAdjustments => Set<CalibrationAdjustment>();

    public DbSet<PerformanceImprovementPlan> PerformanceImprovementPlans => Set<PerformanceImprovementPlan>();

    public DbSet<PipObjective> PipObjectives => Set<PipObjective>();

    public DbSet<TrainingCourse> TrainingCourses => Set<TrainingCourse>();

    public DbSet<TrainingSession> TrainingSessions => Set<TrainingSession>();

    public DbSet<TrainingEnrollment> TrainingEnrollments => Set<TrainingEnrollment>();

    public DbSet<CareerDevelopmentPlan> CareerDevelopmentPlans => Set<CareerDevelopmentPlan>();

    public DbSet<DevelopmentActivity> DevelopmentActivities => Set<DevelopmentActivity>();

    public DbSet<SuccessionPlan> SuccessionPlans => Set<SuccessionPlan>();

    public DbSet<SuccessionCandidate> SuccessionCandidates => Set<SuccessionCandidate>();

    public DbSet<DisciplinaryCase> DisciplinaryCases => Set<DisciplinaryCase>();

    public DbSet<DisciplinaryAction> DisciplinaryActions => Set<DisciplinaryAction>();

    public DbSet<Grievance> Grievances => Set<Grievance>();

    public DbSet<GrievanceInvestigationNote> GrievanceInvestigationNotes => Set<GrievanceInvestigationNote>();

    public DbSet<OccupationalHealthAssessment> OccupationalHealthAssessments => Set<OccupationalHealthAssessment>();

    public DbSet<VaccinationRecord> VaccinationRecords => Set<VaccinationRecord>();

    public DbSet<ExposureIncident> ExposureIncidents => Set<ExposureIncident>();

    public DbSet<ExposureFollowUpTest> ExposureFollowUpTests => Set<ExposureFollowUpTest>();

    public DbSet<SafetyIncident> SafetyIncidents => Set<SafetyIncident>();

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Currency> Currencies => Set<Currency>();

    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();

    public DbSet<CurrencyRevaluationEntry> CurrencyRevaluationEntries => Set<CurrencyRevaluationEntry>();

    public DbSet<GreenLand.Domain.Entities.Billing.CostCenter> BillingCostCenters => Set<GreenLand.Domain.Entities.Billing.CostCenter>();

    public DbSet<ProfitCenter> ProfitCenters => Set<ProfitCenter>();

    public DbSet<PostingRule> PostingRules => Set<PostingRule>();

    public DbSet<AssetCategory> AssetCategories => Set<AssetCategory>();

    public DbSet<AssetClass> AssetClasses => Set<AssetClass>();

    public DbSet<Company> Companies => Set<Company>();

    public DbSet<WarehouseCompany> WarehouseCompanies => Set<WarehouseCompany>();

    public DbSet<BillingDataScope> BillingDataScopes => Set<BillingDataScope>();

    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<Department> Departments => Set<Department>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<BusinessUnit> BusinessUnits => Set<BusinessUnit>();

    public DbSet<GreenLand.Domain.Entities.Billing.Employee> BillingEmployees => Set<GreenLand.Domain.Entities.Billing.Employee>();

    public DbSet<SalesChannel> SalesChannels => Set<SalesChannel>();

    public DbSet<Region> Regions => Set<Region>();

    public DbSet<Contract> Contracts => Set<Contract>();

    public DbSet<CustomDimension> CustomDimensions => Set<CustomDimension>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceLine> SalesInvoiceLines => Set<SalesInvoiceLine>();

    public DbSet<CustomerCreditNote> CustomerCreditNotes => Set<CustomerCreditNote>();

    public DbSet<GreenLand.Domain.Entities.Billing.Supplier> BillingSuppliers => Set<GreenLand.Domain.Entities.Billing.Supplier>();

    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines => Set<PurchaseInvoiceLine>();

    public DbSet<SupplierDebitNote> SupplierDebitNotes => Set<SupplierDebitNote>();

    public DbSet<CustomerPayment> CustomerPayments => Set<CustomerPayment>();

    public DbSet<CustomerPaymentAllocation> CustomerPaymentAllocations => Set<CustomerPaymentAllocation>();

    public DbSet<CustomerPaymentCreditApplication> CustomerPaymentCreditApplications => Set<CustomerPaymentCreditApplication>();

    public DbSet<CustomerPaymentRefund> CustomerPaymentRefunds => Set<CustomerPaymentRefund>();

    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();

    public DbSet<SupplierPaymentAllocation> SupplierPaymentAllocations => Set<SupplierPaymentAllocation>();

    public DbSet<SupplierPaymentCreditApplication> SupplierPaymentCreditApplications => Set<SupplierPaymentCreditApplication>();

    public DbSet<SupplierPaymentRefund> SupplierPaymentRefunds => Set<SupplierPaymentRefund>();

    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();

    public DbSet<BankTransaction> BankTransactions => Set<BankTransaction>();

    public DbSet<BankReconciliation> BankReconciliations => Set<BankReconciliation>();

    public DbSet<BankStatementLine> BankStatementLines => Set<BankStatementLine>();

    public DbSet<BankStatementLineMatch> BankStatementLineMatches => Set<BankStatementLineMatch>();

    public DbSet<PettyCashFund> PettyCashFunds => Set<PettyCashFund>();

    public DbSet<PettyCashTransaction> PettyCashTransactions => Set<PettyCashTransaction>();

    public DbSet<Cheque> Cheques => Set<Cheque>();

    public DbSet<PriceList> PriceLists => Set<PriceList>();

    public DbSet<PriceListLine> PriceListLines => Set<PriceListLine>();

    public DbSet<Salesperson> Salespeople => Set<Salesperson>();

    public DbSet<FixedAsset> FixedAssets => Set<FixedAsset>();

    public DbSet<DepreciationEntry> DepreciationEntries => Set<DepreciationEntry>();

    public DbSet<AssetImpairment> AssetImpairments => Set<AssetImpairment>();

    public DbSet<RevaluationEntry> RevaluationEntries => Set<RevaluationEntry>();

    public DbSet<FiscalYear> FiscalYears => Set<FiscalYear>();

    public DbSet<GreenLand.Domain.Entities.Billing.NumberingSequence> BillingNumberingSequences => Set<GreenLand.Domain.Entities.Billing.NumberingSequence>();

    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();

    public DbSet<PeriodClosingChecklist> PeriodClosingChecklists => Set<PeriodClosingChecklist>();

    public DbSet<PeriodClosingChecklistItem> PeriodClosingChecklistItems => Set<PeriodClosingChecklistItem>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();

    public DbSet<StaffingStandard> StaffingStandards => Set<StaffingStandard>();

    public DbSet<WorkloadAssessment> WorkloadAssessments => Set<WorkloadAssessment>();

    public DbSet<EmployeeAsset> EmployeeAssets => Set<EmployeeAsset>();

    public DbSet<HrTicket> HrTickets => Set<HrTicket>();

    public DbSet<TicketComment> TicketComments => Set<TicketComment>();

    public DbSet<OffboardingCase> OffboardingCases => Set<OffboardingCase>();

    public DbSet<ResignationRequest> ResignationRequests => Set<ResignationRequest>();

    public DbSet<OffboardingClearance> OffboardingClearances => Set<OffboardingClearance>();

    public DbSet<KnowledgeTransferTask> KnowledgeTransferTasks => Set<KnowledgeTransferTask>();

    public DbSet<ComplianceException> ComplianceExceptions => Set<ComplianceException>();

    public DbSet<ServiceBreak> ServiceBreaks => Set<ServiceBreak>();

    public DbSet<BusinessRuleDefinition> BusinessRuleDefinitions => Set<BusinessRuleDefinition>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<FacilityBankAccount> FacilityBankAccounts => Set<FacilityBankAccount>();

    public DbSet<GreenLand.Domain.Entities.Hr.NumberingSequence> NumberingSequences => Set<GreenLand.Domain.Entities.Hr.NumberingSequence>();

    public DbSet<EndOfServicePolicy> EndOfServicePolicies => Set<EndOfServicePolicy>();

    public DbSet<SchedulingPolicy> SchedulingPolicies => Set<SchedulingPolicy>();

    public DbSet<WorkCalendar> WorkCalendars => Set<WorkCalendar>();

    public DbSet<WorkforcePlanningScenario> WorkforcePlanningScenarios => Set<WorkforcePlanningScenario>();

    public DbSet<RecordRetentionPolicy> RecordRetentionPolicies => Set<RecordRetentionPolicy>();

    public DbSet<LegalHold> LegalHolds => Set<LegalHold>();

    public DbSet<WorkAuthorization> WorkAuthorizations => Set<WorkAuthorization>();

    public DbSet<Committee> Committees => Set<Committee>();

    public DbSet<CommitteeMember> CommitteeMembers => Set<CommitteeMember>();

    public DbSet<CommitteeMeeting> CommitteeMeetings => Set<CommitteeMeeting>();

    public DbSet<CommitteeMeetingAttendee> CommitteeMeetingAttendees => Set<CommitteeMeetingAttendee>();

    public DbSet<CommitteeDecision> CommitteeDecisions => Set<CommitteeDecision>();

    public DbSet<CommitteeAgendaItem> CommitteeAgendaItems => Set<CommitteeAgendaItem>();

    public DbSet<Survey> Surveys => Set<Survey>();

    public DbSet<SurveyQuestion> SurveyQuestions => Set<SurveyQuestion>();

    public DbSet<SurveyResponse> SurveyResponses => Set<SurveyResponse>();

    public DbSet<SurveyAnswer> SurveyAnswers => Set<SurveyAnswer>();

    public DbSet<EmployeePreference> EmployeePreferences => Set<EmployeePreference>();

    public DbSet<EmployeePreferredShift> EmployeePreferredShifts => Set<EmployeePreferredShift>();

    public DbSet<EmployeeUnavailablePeriod> EmployeeUnavailablePeriods => Set<EmployeeUnavailablePeriod>();

    public DbSet<EmployeePreferredDayOff> EmployeePreferredDaysOff => Set<EmployeePreferredDayOff>();

    public DbSet<StaffingPool> StaffingPools => Set<StaffingPool>();

    public DbSet<StaffingPoolMember> StaffingPoolMembers => Set<StaffingPoolMember>();

    public DbSet<StaffingPoolEligibleDepartment> StaffingPoolEligibleDepartments => Set<StaffingPoolEligibleDepartment>();

    // Generic cross-module workflow platform (task/notification/timer engine) -- distinct from HR's own
    // engine above. Property names are Platform*-prefixed only where the entity name collides with an
    // HR one; everything else keeps its plain name since there's no ambiguity.
    public DbSet<GreenLand.Domain.Entities.Workflow.WorkflowDefinition> PlatformWorkflowDefinitions => Set<GreenLand.Domain.Entities.Workflow.WorkflowDefinition>();

    public DbSet<Budget> Budgets => Set<Budget>();

    public DbSet<BudgetLine> BudgetLines => Set<BudgetLine>();

    public DbSet<TaxCode> TaxCodes => Set<TaxCode>();

    public DbSet<TaxTransaction> TaxTransactions => Set<TaxTransaction>();

    public DbSet<TaxGroup> TaxGroups => Set<TaxGroup>();

    public DbSet<TaxGroupMember> TaxGroupMembers => Set<TaxGroupMember>();

    public DbSet<DiscountRuleSet> DiscountRuleSets => Set<DiscountRuleSet>();

    public DbSet<DiscountRule> DiscountRules => Set<DiscountRule>();

    public DbSet<DiscountCalculationPolicy> DiscountCalculationPolicies => Set<DiscountCalculationPolicy>();

    public DbSet<CreditControlPolicy> CreditControlPolicies => Set<CreditControlPolicy>();

    public DbSet<CreditLimitApproval> CreditLimitApprovals => Set<CreditLimitApproval>();

    public DbSet<SalesControlPolicy> SalesControlPolicies => Set<SalesControlPolicy>();

    public DbSet<ItemSalesControl> ItemSalesControls => Set<ItemSalesControl>();

    public DbSet<SalesControlApproval> SalesControlApprovals => Set<SalesControlApproval>();


    public DbSet<RoundingPolicy> RoundingPolicies => Set<RoundingPolicy>();

    public DbSet<RecurringJournalTemplate> RecurringJournalTemplates => Set<RecurringJournalTemplate>();

    public DbSet<IntercompanyTransaction> IntercompanyTransactions => Set<IntercompanyTransaction>();

    public DbSet<RecurringJournalTemplateLine> RecurringJournalTemplateLines => Set<RecurringJournalTemplateLine>();

    public DbSet<RecurringJournalRun> RecurringJournalRuns => Set<RecurringJournalRun>();

    public DbSet<RecurringSalesInvoice> RecurringSalesInvoices => Set<RecurringSalesInvoice>();

    public DbSet<RecurringSalesInvoiceLine> RecurringSalesInvoiceLines => Set<RecurringSalesInvoiceLine>();

    public DbSet<RecurringSalesInvoiceRun> RecurringSalesInvoiceRuns => Set<RecurringSalesInvoiceRun>();

    public DbSet<LandedCostAllocation> LandedCostAllocations => Set<LandedCostAllocation>();

    public DbSet<LandedCostReceiptLine> LandedCostReceiptLines => Set<LandedCostReceiptLine>();

    public DbSet<LandedCostCharge> LandedCostCharges => Set<LandedCostCharge>();

    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<QuotationLine> QuotationLines => Set<QuotationLine>();

    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesOrderLine> SalesOrderLines => Set<SalesOrderLine>();

    public DbSet<DeliveryNote> DeliveryNotes => Set<DeliveryNote>();
    public DbSet<DeliveryNoteLine> DeliveryNoteLines => Set<DeliveryNoteLine>();

    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnLine> SalesReturnLines => Set<SalesReturnLine>();

    public DbSet<CustomerGroup> CustomerGroups => Set<CustomerGroup>();

    public DbSet<SalesTarget> SalesTargets => Set<SalesTarget>();

    public DbSet<CommissionRule> CommissionRules => Set<CommissionRule>();

    public DbSet<SalesTerritory> SalesTerritories => Set<SalesTerritory>();

    public DbSet<SalesTeam> SalesTeams => Set<SalesTeam>();

    public DbSet<WorkflowDefinitionVersion> WorkflowDefinitionVersions => Set<WorkflowDefinitionVersion>();

    public DbSet<GreenLand.Domain.Entities.Workflow.WorkflowInstance> PlatformWorkflowInstances => Set<GreenLand.Domain.Entities.Workflow.WorkflowInstance>();

    public DbSet<GreenLand.Domain.Entities.Workflow.WorkflowStepInstance> PlatformWorkflowStepInstances => Set<GreenLand.Domain.Entities.Workflow.WorkflowStepInstance>();

    public DbSet<WorkflowTask> WorkflowTasks => Set<WorkflowTask>();

    public DbSet<QueueTask> QueueTasks => Set<QueueTask>();

    public DbSet<WorkflowApprovalDecision> WorkflowApprovalDecisions => Set<WorkflowApprovalDecision>();

    public DbSet<WorkflowAuditEvent> WorkflowAuditEvents => Set<WorkflowAuditEvent>();

    public DbSet<WorkflowNotification> WorkflowNotifications => Set<WorkflowNotification>();

    public DbSet<WorkflowTimer> WorkflowTimers => Set<WorkflowTimer>();

    public DbSet<WorkflowTaskComment> WorkflowTaskComments => Set<WorkflowTaskComment>();

    public DbSet<GreenLand.Domain.Entities.Workflow.WorkflowDelegation> PlatformWorkflowDelegations => Set<GreenLand.Domain.Entities.Workflow.WorkflowDelegation>();

    public DbSet<WorkflowNotificationTemplate> WorkflowNotificationTemplates => Set<WorkflowNotificationTemplate>();

    public DbSet<WorkflowNotificationTemplateVersion> WorkflowNotificationTemplateVersions => Set<WorkflowNotificationTemplateVersion>();

    public DbSet<WorkflowNotificationDelivery> WorkflowNotificationDeliveries => Set<WorkflowNotificationDelivery>();

    public DbSet<WorkflowNotificationPreference> WorkflowNotificationPreferences => Set<WorkflowNotificationPreference>();

    public DbSet<SavedReportFilter> SavedReportFilters => Set<SavedReportFilter>();
    public DbSet<UserUiPreference> UserUiPreferences => Set<UserUiPreference>();

    public DbSet<WorkflowEntityType> WorkflowEntityTypes => Set<WorkflowEntityType>();

    public DbSet<ClinicalCatalog> ClinicalCatalogs => Set<ClinicalCatalog>();

    public DbSet<ClinicalCatalogItem> ClinicalCatalogItems => Set<ClinicalCatalogItem>();

    public DbSet<FrequencyDefinition> FrequencyDefinitions => Set<FrequencyDefinition>();

    public DbSet<DiagnosisDefinition> DiagnosisDefinitions => Set<DiagnosisDefinition>();

    public DbSet<MedicationDefinition> MedicationDefinitions => Set<MedicationDefinition>();

    public DbSet<ProcedureDefinition> ProcedureDefinitions => Set<ProcedureDefinition>();

    public DbSet<LabTestDefinition> LabTestDefinitions => Set<LabTestDefinition>();

    public DbSet<RadiologyStudyDefinition> RadiologyStudyDefinitions => Set<RadiologyStudyDefinition>();

    public DbSet<Ward> Wards => Set<Ward>();

    public DbSet<Room> Rooms => Set<Room>();

    public DbSet<FacilityBuilding> FacilityBuildings => Set<FacilityBuilding>();

    public DbSet<FacilityFloor> FacilityFloors => Set<FacilityFloor>();

    public DbSet<FacilitySpace> FacilitySpaces => Set<FacilitySpace>();

    public DbSet<Bed> Beds => Set<Bed>();

    public DbSet<Admission> Admissions => Set<Admission>();

    public DbSet<AdmissionTransfer> AdmissionTransfers => Set<AdmissionTransfer>();

    public DbSet<MedicationAdministration> MedicationAdministrations => Set<MedicationAdministration>();

    public DbSet<ProcedureRecord> ProcedureRecords => Set<ProcedureRecord>();

    public DbSet<Immunization> Immunizations => Set<Immunization>();

    public DbSet<PatientDevice> PatientDevices => Set<PatientDevice>();

    public DbSet<PatientConsent> PatientConsents => Set<PatientConsent>();

    public DbSet<FollowUp> FollowUps => Set<FollowUp>();

    public DbSet<NursingTaskTypeSetting> NursingTaskTypeSettings => Set<NursingTaskTypeSetting>();

    public DbSet<OutcomeMeasure> OutcomeMeasures => Set<OutcomeMeasure>();

    public DbSet<PhysiotherapyAssessment> PhysiotherapyAssessments => Set<PhysiotherapyAssessment>();

    public DbSet<OutcomeMeasureResponse> OutcomeMeasureResponses => Set<OutcomeMeasureResponse>();

    public DbSet<OutcomeInstrumentSetting> OutcomeInstrumentSettings => Set<OutcomeInstrumentSetting>();

    public DbSet<ClinicSchedule> ClinicSchedules => Set<ClinicSchedule>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<AppointmentReminder> AppointmentReminders => Set<AppointmentReminder>();

    public DbSet<AppointmentReminderSettings> AppointmentReminderSettings => Set<AppointmentReminderSettings>();

    public DbSet<ClinicQueueEntry> ClinicQueueEntries => Set<ClinicQueueEntry>();

    public DbSet<BillableService> BillableServices => Set<BillableService>();

    public DbSet<PatientCharge> PatientCharges => Set<PatientCharge>();

    public DbSet<PatientChargePolicy> PatientChargePolicies => Set<PatientChargePolicy>();

    public DbSet<InsurancePayer> InsurancePayers => Set<InsurancePayer>();

    public DbSet<PayerPlan> PayerPlans => Set<PayerPlan>();

    public DbSet<PayerPlanCoverage> PayerPlanCoverages => Set<PayerPlanCoverage>();

    public DbSet<PatientInsurance> PatientInsurances => Set<PatientInsurance>();

    public DbSet<InsuranceClaimBatch> InsuranceClaimBatches => Set<InsuranceClaimBatch>();

    public DbSet<DischargeSummary> DischargeSummaries => Set<DischargeSummary>();

    public DbSet<TriageAssessment> TriageAssessments => Set<TriageAssessment>();

    public DbSet<Accrual> Accruals => Set<Accrual>();

    public DbSet<PrepaidSchedule> PrepaidSchedules => Set<PrepaidSchedule>();

    public DbSet<PrepaidScheduleLine> PrepaidScheduleLines => Set<PrepaidScheduleLine>();

    public DbSet<OrderSet> OrderSets => Set<OrderSet>();

    public DbSet<OrderSetItem> OrderSetItems => Set<OrderSetItem>();

    public DbSet<ClinicianOrderFavourite> ClinicianOrderFavourites => Set<ClinicianOrderFavourite>();

    public DbSet<SurgeryCase> SurgeryCases => Set<SurgeryCase>();

    public DbSet<AnaesthesiaRecord> AnaesthesiaRecords => Set<AnaesthesiaRecord>();

    public DbSet<AnaesthesiaEvent> AnaesthesiaEvents => Set<AnaesthesiaEvent>();

    public DbSet<NursingHandover> NursingHandovers => Set<NursingHandover>();

    public DbSet<RecordCorrectionRequest> RecordCorrectionRequests => Set<RecordCorrectionRequest>();

    public DbSet<DrugInteractionRule> DrugInteractionRules => Set<DrugInteractionRule>();

    public DbSet<AllergyCrossReactivityRule> AllergyCrossReactivityRules => Set<AllergyCrossReactivityRule>();

    public DbSet<MedicationDoseRule> MedicationDoseRules => Set<MedicationDoseRule>();

    public DbSet<DecisionSupportImportBatch> DecisionSupportImportBatches => Set<DecisionSupportImportBatch>();

    public DbSet<GrowthReference> GrowthReferences => Set<GrowthReference>();

    public DbSet<PatientMergeRequest> PatientMergeRequests => Set<PatientMergeRequest>();

    public DbSet<PacsConfiguration> PacsConfigurations => Set<PacsConfiguration>();

    public DbSet<LaborRecord> LaborRecords => Set<LaborRecord>();

    public DbSet<LaborObservation> LaborObservations => Set<LaborObservation>();

    public DbSet<DeliveryRecord> DeliveryRecords => Set<DeliveryRecord>();

    public DbSet<NewbornRecord> NewbornRecords => Set<NewbornRecord>();

    public DbSet<EarlyWarningBand> EarlyWarningBands => Set<EarlyWarningBand>();

    /// <summary>Which bundled reference datasets are loaded, at which version, and from where.</summary>
    public DbSet<ReferenceDatasetLoad> ReferenceDatasetLoads => Set<ReferenceDatasetLoad>();

    public DbSet<PharmacyLocation> PharmacyLocations => Set<PharmacyLocation>();

    public DbSet<MedicationConcept> MedicationConcepts => Set<MedicationConcept>();

    public DbSet<MedicationConceptIngredient> MedicationConceptIngredients => Set<MedicationConceptIngredient>();

    public DbSet<MedicationConceptRoute> MedicationConceptRoutes => Set<MedicationConceptRoute>();

    public DbSet<MedicationSynonym> MedicationSynonyms => Set<MedicationSynonym>();

    public DbSet<MedicationProduct> MedicationProducts => Set<MedicationProduct>();
    public DbSet<MedicationSubstitutionGroup> MedicationSubstitutionGroups => Set<MedicationSubstitutionGroup>();

    public DbSet<MedicationProductFacilityPreference> MedicationProductFacilityPreferences => Set<MedicationProductFacilityPreference>();

    public DbSet<PharmacyStockWorklistItem> PharmacyStockWorklistItems => Set<PharmacyStockWorklistItem>();

    public DbSet<PharmacyReplenishmentRecommendation> PharmacyReplenishmentRecommendations => Set<PharmacyReplenishmentRecommendation>();

    public DbSet<PharmaceuticalAcceptance> PharmaceuticalAcceptances => Set<PharmaceuticalAcceptance>();

    public DbSet<PharmacyLabelTemplate> PharmacyLabelTemplates => Set<PharmacyLabelTemplate>();

    public DbSet<LabelPrintRecord> LabelPrintRecords => Set<LabelPrintRecord>();

    public DbSet<OutpatientDispensingPolicy> OutpatientDispensingPolicies => Set<OutpatientDispensingPolicy>();

    public DbSet<OutpatientPrescription> OutpatientPrescriptions => Set<OutpatientPrescription>();

    public DbSet<OutpatientPrescriptionFill> OutpatientPrescriptionFills => Set<OutpatientPrescriptionFill>();

    public DbSet<PickupTicket> PickupTickets => Set<PickupTicket>();

    public DbSet<DispenseHandover> DispenseHandovers => Set<DispenseHandover>();

    public DbSet<CounselingRecord> CounselingRecords => Set<CounselingRecord>();

    public DbSet<CounselingTopicCovered> CounselingTopicsCovered => Set<CounselingTopicCovered>();

    public DbSet<CounselingPolicy> CounselingPolicies => Set<CounselingPolicy>();

    public DbSet<PharmacyAuthorizationRequest> PharmacyAuthorizationRequests => Set<PharmacyAuthorizationRequest>();

    public DbSet<LasaGroup> LasaGroups => Set<LasaGroup>();

    public DbSet<LasaGroupMember> LasaGroupMembers => Set<LasaGroupMember>();

    public DbSet<HighAlertPolicy> HighAlertPolicies => Set<HighAlertPolicy>();

    public DbSet<HighAlertOverride> HighAlertOverrides => Set<HighAlertOverride>();

    public DbSet<CdsRule> CdsRules => Set<CdsRule>();

    public DbSet<VerificationRuleEvaluation> VerificationRuleEvaluations => Set<VerificationRuleEvaluation>();

    public DbSet<CdsDemotionProposal> CdsDemotionProposals => Set<CdsDemotionProposal>();

    public DbSet<CaseSupply> CaseSupplies => Set<CaseSupply>();

    public DbSet<CaseSupplyLine> CaseSupplyLines => Set<CaseSupplyLine>();

    public DbSet<DestructionBatch> DestructionBatches => Set<DestructionBatch>();

    public DbSet<DestructionBatchLine> DestructionBatchLines => Set<DestructionBatchLine>();

    public DbSet<PatientParameterFreshnessPolicy> PatientParameterFreshnessPolicies => Set<PatientParameterFreshnessPolicy>();

    public DbSet<DoseCalculation> DoseCalculations => Set<DoseCalculation>();

    public DbSet<AntimicrobialCourse> AntimicrobialCourses => Set<AntimicrobialCourse>();

    public DbSet<AntimicrobialPolicy> AntimicrobialPolicies => Set<AntimicrobialPolicy>();

    public DbSet<ControlledAuthorization> ControlledAuthorizations => Set<ControlledAuthorization>();

    public DbSet<ControlledDestruction> ControlledDestructions => Set<ControlledDestruction>();

    public DbSet<ControlledAccessRecord> ControlledAccessRecords => Set<ControlledAccessRecord>();

    public DbSet<PharmacyLocationHours> PharmacyLocationHours => Set<PharmacyLocationHours>();

    public DbSet<RoutingRule> RoutingRules => Set<RoutingRule>();

    public DbSet<AfterHoursEvent> AfterHoursEvents => Set<AfterHoursEvent>();

    public DbSet<PharmacyAttachment> PharmacyAttachments => Set<PharmacyAttachment>();

    public DbSet<PharmacyAttachmentDownload> PharmacyAttachmentDownloads => Set<PharmacyAttachmentDownload>();

    public DbSet<ReturnEligibilityPolicy> ReturnEligibilityPolicies => Set<ReturnEligibilityPolicy>();

    public DbSet<DoseDisposition> DoseDispositions => Set<DoseDisposition>();

    public DbSet<FirstDoseTracking> FirstDoseTrackings => Set<FirstDoseTracking>();

    public DbSet<PharmacyReconciliationReview> PharmacyReconciliationReviews => Set<PharmacyReconciliationReview>();

    public DbSet<PharmacyReconciliationItem> PharmacyReconciliationItems => Set<PharmacyReconciliationItem>();

    public DbSet<PharmacyDischargePlan> PharmacyDischargePlans => Set<PharmacyDischargePlan>();

    public DbSet<PharmacyDischargeLine> PharmacyDischargeLines => Set<PharmacyDischargeLine>();

    public DbSet<SubstitutionRule> SubstitutionRules => Set<SubstitutionRule>();

    public DbSet<SubstitutionAcknowledgement> SubstitutionAcknowledgements => Set<SubstitutionAcknowledgement>();

    public DbSet<PharmacyPermissionSuspension> PharmacyPermissionSuspensions => Set<PharmacyPermissionSuspension>();

    public DbSet<PharmacyBreakGlassAccess> PharmacyBreakGlassAccesses => Set<PharmacyBreakGlassAccess>();


    public DbSet<ColdChainReview> ColdChainReviews => Set<ColdChainReview>();

    public DbSet<ColdChainReviewLot> ColdChainReviewLots => Set<ColdChainReviewLot>();

    public DbSet<ColdChainHandoff> ColdChainHandoffs => Set<ColdChainHandoff>();

    public DbSet<MedicationKitTemplate> MedicationKitTemplates => Set<MedicationKitTemplate>();

    public DbSet<MedicationKitTemplateLine> MedicationKitTemplateLines => Set<MedicationKitTemplateLine>();

    public DbSet<MedicationKit> MedicationKits => Set<MedicationKit>();

    public DbSet<MedicationKitComponent> MedicationKitComponents => Set<MedicationKitComponent>();

    public DbSet<FloorStockList> FloorStockLists => Set<FloorStockList>();

    public DbSet<FloorStockListLine> FloorStockListLines => Set<FloorStockListLine>();

    public DbSet<FloorStockReplenishment> FloorStockReplenishments => Set<FloorStockReplenishment>();

    public DbSet<FloorStockReplenishmentLine> FloorStockReplenishmentLines => Set<FloorStockReplenishmentLine>();

    public DbSet<PharmaceuticalAcceptancePolicy> PharmaceuticalAcceptancePolicies => Set<PharmaceuticalAcceptancePolicy>();

    public DbSet<LotSelectionPolicy> LotSelectionPolicies => Set<LotSelectionPolicy>();

    public DbSet<PharmacyReservationPolicy> PharmacyReservationPolicies => Set<PharmacyReservationPolicy>();


    public DbSet<FormularyEntry> FormularyEntries => Set<FormularyEntry>();

    public DbSet<FormularyRestriction> FormularyRestrictions => Set<FormularyRestriction>();

    public DbSet<MedicationAlternative> MedicationAlternatives => Set<MedicationAlternative>();
    public DbSet<PharmacyOrder> PharmacyOrders => Set<PharmacyOrder>();

    public DbSet<PharmacyVerification> PharmacyVerifications => Set<PharmacyVerification>();

    public DbSet<VerificationIssue> VerificationIssues => Set<VerificationIssue>();

    public DbSet<PrescriberClarification> PrescriberClarifications => Set<PrescriberClarification>();

    public DbSet<Dispense> Dispenses => Set<Dispense>();

    public DbSet<DispenseLine> DispenseLines => Set<DispenseLine>();

    public DbSet<LotAllocation> DispenseLineLotAllocations => Set<LotAllocation>();
    public DbSet<PharmacyReturn> PharmacyReturns => Set<PharmacyReturn>();

    public DbSet<PharmacyReturnLine> PharmacyReturnLines => Set<PharmacyReturnLine>();
    public DbSet<ClinicalPharmacyIntervention> ClinicalPharmacyInterventions => Set<ClinicalPharmacyIntervention>();

    public DbSet<ControlledDrugRegisterEntry> ControlledDrugRegisterEntries => Set<ControlledDrugRegisterEntry>();

    public DbSet<ControlledDrugReconciliation> ControlledDrugReconciliations => Set<ControlledDrugReconciliation>();

    public DbSet<ControlledDrugDiscrepancy> ControlledDrugDiscrepancies => Set<ControlledDrugDiscrepancy>();
    public DbSet<CompoundingFormula> CompoundingFormulas => Set<CompoundingFormula>();

    public DbSet<CompoundingFormulaVersion> CompoundingFormulaVersions => Set<CompoundingFormulaVersion>();

    public DbSet<CompoundingFormulaIngredient> CompoundingFormulaIngredients => Set<CompoundingFormulaIngredient>();

    public DbSet<CompoundingOrder> CompoundingOrders => Set<CompoundingOrder>();

    public DbSet<CompoundedPreparation> CompoundedPreparations => Set<CompoundedPreparation>();

    public DbSet<CompoundingIngredientUse> CompoundingIngredientUses => Set<CompoundingIngredientUse>();

    public DbSet<PreparationClinicalContext> PreparationClinicalContexts => Set<PreparationClinicalContext>();

    public DbSet<PreparationLabValue> PreparationLabValues => Set<PreparationLabValue>();

    public DbSet<PreparationSafetyCheck> PreparationSafetyChecks => Set<PreparationSafetyCheck>();

    public DbSet<PreparationVerificationCheck> PreparationVerificationChecks => Set<PreparationVerificationCheck>();

    public DbSet<PatientLeaflet> PatientLeaflets => Set<PatientLeaflet>();

    public DbSet<PatientLeafletVersion> PatientLeafletVersions => Set<PatientLeafletVersion>();

    public DbSet<InterchangeCondition> InterchangeConditions => Set<InterchangeCondition>();

    public DbSet<InterchangeDoseMapping> InterchangeDoseMappings => Set<InterchangeDoseMapping>();

    public DbSet<InterchangeApplication> InterchangeApplications => Set<InterchangeApplication>();

    public DbSet<PharmacyDevice> PharmacyDevices => Set<PharmacyDevice>();

    public DbSet<PharmacyDeviceCommand> PharmacyDeviceCommands => Set<PharmacyDeviceCommand>();

    public DbSet<NutritionSafetyLimit> NutritionSafetyLimits => Set<NutritionSafetyLimit>();

    public DbSet<PreparationNutritionFactor> PreparationNutritionFactors => Set<PreparationNutritionFactor>();

    public DbSet<OncologyProtocol> OncologyProtocols => Set<OncologyProtocol>();

    public DbSet<OncologyProtocolVersion> OncologyProtocolVersions => Set<OncologyProtocolVersion>();

    public DbSet<OncologyProtocolDay> OncologyProtocolDays => Set<OncologyProtocolDay>();

    public DbSet<OncologyProtocolDoseBand> OncologyProtocolDoseBands => Set<OncologyProtocolDoseBand>();

    public DbSet<OncologyDoseBandCheck> OncologyDoseBandChecks => Set<OncologyDoseBandCheck>();

    public DbSet<CleanRoomWorkArea> CleanRoomWorkAreas => Set<CleanRoomWorkArea>();

    public DbSet<EnvironmentalLimit> EnvironmentalLimits => Set<EnvironmentalLimit>();

    public DbSet<EnvironmentalReading> EnvironmentalReadings => Set<EnvironmentalReading>();

    public DbSet<EnvironmentalReadingValue> EnvironmentalReadingValues => Set<EnvironmentalReadingValue>();

    public DbSet<EnvironmentalExcursion> EnvironmentalExcursions => Set<EnvironmentalExcursion>();

    public DbSet<EnvironmentalExcursionPreparation> EnvironmentalExcursionPreparations => Set<EnvironmentalExcursionPreparation>();

    public DbSet<NutritionComponentProfile> NutritionComponentProfiles => Set<NutritionComponentProfile>();

    public DbSet<NutritionOrderComponent> NutritionOrderComponents => Set<NutritionOrderComponent>();

    public DbSet<MedicationShortage> MedicationShortages => Set<MedicationShortage>();

    public DbSet<RecallFollowUp> RecallFollowUps => Set<RecallFollowUp>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // Trigram matching for the medication pickers (HIS-071): the ILIKE searches over generic and
        // brand names use GIN gin_trgm_ops indexes, which need this extension on the database.
        modelBuilder.HasPostgresExtension("pg_trgm");

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(AuditableEntity).IsAssignableFrom(entityType.ClrType))
                continue;

            modelBuilder.Entity(entityType.ClrType)
                .HasQueryFilter(SoftDeleteFilterFactory.Build(entityType.ClrType));
        }
    }

    // The interface path goes through the override below, not straight to base: translating in one place
    // and bypassing it in the other is how half a codebase ends up reporting 500s.
    async Task<int> IApplicationDbContext.SaveChangesAsync(CancellationToken cancellationToken) =>
        await SaveChangesAsync(cancellationToken);

    void IApplicationDbContext.DetachAllTracked() => ChangeTracker.Clear();

    /// <summary>
    /// Turns a provider unique violation into <see cref="UniqueConstraintViolationException"/> (HIS-224).
    ///
    /// <para>
    /// <b>Here rather than in a handler</b>, because every write goes through it: two endpoints numbered
    /// documents by counting rows, and when that produced a duplicate the caller got a raw
    /// <c>DbUpdateException</c> and a 500. Fixing the numbering without fixing the reporting would have left
    /// the next duplicate — a hand-entered claim number, a re-used code — just as silent.
    /// </para>
    ///
    /// <para>
    /// Both save paths are covered. The synchronous one is what most test seeding uses, and a duplicate is a
    /// duplicate whichever way it was written.
    /// </para>
    /// </summary>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new UniqueConstraintViolationException(exception);
        }
    }

    public override int SaveChanges()
    {
        try
        {
            return base.SaveChanges();
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new UniqueConstraintViolationException(exception);
        }
    }

    /// <summary>
    /// <b>EF Core exposes no portable "this was a unique violation" signal</b>, so this reads the provider
    /// exception underneath — and the two arms are deliberately unlike each other.
    ///
    /// <para>
    /// PostgreSQL is a <b>typed</b> check: Npgsql is a real reference of this project, so
    /// <c>PostgresException.SqlState</c> against <c>23505</c> is exact and needs no string matching.
    /// </para>
    ///
    /// <para>
    /// SQLite is matched by <b>type name and message</b>, because <c>Microsoft.Data.Sqlite</c> is a test-only
    /// dependency that production deliberately does not reference — adding it to ship a type check would pull
    /// a second database driver into the deployed application to serve a test fixture. Its wording
    /// (<c>"UNIQUE constraint failed"</c>) is fixed in SQLite's own C source and is not localised, which is
    /// what makes the match safe enough to rely on. HIS-223 met the same two-provider problem and chose a
    /// read over a caught exception precisely to avoid this; here there is nothing to read, so the honest
    /// option is to match and say so.
    /// </para>
    /// </summary>
    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            if (inner is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                return true;

            if (inner.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException"
                && inner.Message.Contains("UNIQUE constraint failed", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
