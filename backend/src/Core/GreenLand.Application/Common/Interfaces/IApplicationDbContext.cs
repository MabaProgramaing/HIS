using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.FacilityLayout;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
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

    DbSet<GreenLand.Domain.Entities.Inventory.Supplier> Suppliers { get; }

    DbSet<PurchaseOrder> PurchaseOrders { get; }

    DbSet<PurchaseOrderLine> PurchaseOrderLines { get; }

    DbSet<GoodsReceipt> GoodsReceipts { get; }

    DbSet<ReceiptDiscrepancy> ReceiptDiscrepancies { get; }

    DbSet<QualityInspection> QualityInspections { get; }

    DbSet<QualityInspectionLine> QualityInspectionLines { get; }

    DbSet<SupplierReturn> SupplierReturns { get; }

    DbSet<SupplierReturnLine> SupplierReturnLines { get; }

    DbSet<PurchaseInvoiceReference> PurchaseInvoiceReferences { get; }

    DbSet<StockReservation> StockReservations { get; }

    DbSet<DepartmentRequisition> DepartmentRequisitions { get; }

    DbSet<DepartmentRequisitionLine> DepartmentRequisitionLines { get; }

    DbSet<PickList> PickLists { get; }

    DbSet<PickLine> PickLines { get; }

    DbSet<StockTransfer> StockTransfers { get; }

    DbSet<StockTransferLine> StockTransferLines { get; }

    DbSet<PickingStrategyPolicy> PickingStrategyPolicies { get; }

    DbSet<ProcedureTemplate> ProcedureTemplates { get; }

    DbSet<ProcedureTemplateVersion> ProcedureTemplateVersions { get; }

    DbSet<ProcedureBomLine> ProcedureBomLines { get; }

    DbSet<LogicalKit> LogicalKits { get; }

    DbSet<KitComponent> KitComponents { get; }

    DbSet<PatientConsumption> PatientConsumptions { get; }

    DbSet<ReturnTransaction> ReturnTransactions { get; }
    DbSet<DisposalRequest> DisposalRequests { get; }

    DbSet<ProductRecall> ProductRecalls { get; }

    DbSet<ProductRecallLot> ProductRecallLots { get; }

    DbSet<ConsignmentAgreement> ConsignmentAgreements { get; }

    DbSet<ConsignmentAgreementLine> ConsignmentAgreementLines { get; }

    DbSet<ConsignmentConsumption> ConsignmentConsumptions { get; }

    DbSet<StockParLevel> StockParLevels { get; }

    DbSet<KanbanBin> KanbanBins { get; }

    DbSet<ItemClassification> ItemClassifications { get; }

    DbSet<ItemBarcode> ItemBarcodes { get; }

    DbSet<EquipmentUnit> EquipmentUnits { get; }

    DbSet<EquipmentAssignment> EquipmentAssignments { get; }

    DbSet<LabelTemplate> LabelTemplates { get; }

    DbSet<TemperatureReading> TemperatureReadings { get; }

    DbSet<TemperatureExcursion> TemperatureExcursions { get; }

    DbSet<GoodsReceiptLine> GoodsReceiptLines { get; }

    DbSet<WarehouseTransfer> WarehouseTransfers { get; }

    DbSet<WarehouseTransferLine> WarehouseTransferLines { get; }

    DbSet<CycleCount> CycleCounts { get; }

    DbSet<CycleCountLine> CycleCountLines { get; }

    DbSet<Manufacturer> Manufacturers { get; }

    DbSet<SupplierItem> SupplierItems { get; }

    DbSet<ItemUnitConversion> ItemUnitConversions { get; }

    DbSet<PurchaseRequisition> PurchaseRequisitions { get; }

    DbSet<PurchaseRequisitionLine> PurchaseRequisitionLines { get; }

    DbSet<RequestForQuotation> RequestsForQuotation { get; }

    DbSet<RfqLine> RfqLines { get; }

    DbSet<RfqSupplierInvitation> RfqSupplierInvitations { get; }

    DbSet<SupplierQuotation> SupplierQuotations { get; }

    DbSet<SupplierQuotationLine> SupplierQuotationLines { get; }

    DbSet<PurchaseOrderDeliverySchedule> PurchaseOrderDeliverySchedules { get; }

    DbSet<PurchaseOrderAmendment> PurchaseOrderAmendments { get; }

    DbSet<SupplierConfirmation> SupplierConfirmations { get; }

    DbSet<SupplierConfirmationLine> SupplierConfirmationLines { get; }

    DbSet<StockLot> StockLots { get; }

    DbSet<StockSerial> StockSerials { get; }

    DbSet<StockBalance> StockBalances { get; }

    DbSet<ItemCostState> ItemCostStates { get; }

    DbSet<InventoryPostingAccountMap> InventoryPostingAccountMaps { get; }

    DbSet<DocumentNumberPolicy> DocumentNumberPolicies { get; }

    DbSet<InventoryAlertRule> InventoryAlertRules { get; }

    DbSet<InventoryCostLayer> InventoryCostLayers { get; }

    DbSet<InventoryCostingPolicy> InventoryCostingPolicies { get; }

    DbSet<ReceiptTolerancePolicy> ReceiptTolerancePolicies { get; }

    DbSet<RfidTag> RfidTags { get; }

    DbSet<RfidRead> RfidReads { get; }

    DbSet<AdvanceShippingNotice> AdvanceShippingNotices { get; }

    DbSet<AdvanceShippingNoticeLine> AdvanceShippingNoticeLines { get; }

    DbSet<SupplierContract> SupplierContracts { get; }

    DbSet<SupplierContractLine> SupplierContractLines { get; }

    DbSet<SupplierContractVolumeBreak> SupplierContractVolumeBreaks { get; }

    DbSet<ReplenishmentSuggestion> ReplenishmentSuggestions { get; }

    DbSet<InventoryAdjustment> InventoryAdjustments { get; }

    DbSet<InventoryAdjustmentLine> InventoryAdjustmentLines { get; }

    DbSet<ExternalProcessReference> ExternalProcessReferences { get; }

    DbSet<OutboxMessage> OutboxMessages { get; }

    DbSet<ClientApplication> ClientApplications { get; }

    DbSet<ApiKey> ApiKeys { get; }

    DbSet<IntegrationAuditEntry> IntegrationAuditEntries { get; }

    DbSet<WebhookSubscription> WebhookSubscriptions { get; }

    DbSet<WebhookDelivery> WebhookDeliveries { get; }

    DbSet<BillingNotification> BillingNotifications { get; }

    DbSet<BillingNotificationPreference> BillingNotificationPreferences { get; }

    DbSet<BillingNotificationProfile> BillingNotificationProfiles { get; }

    DbSet<InboxMessage> InboxMessages { get; }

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

    DbSet<OrgUnitParentHistory> OrgUnitParentHistories { get; }

    DbSet<GreenLand.Domain.Entities.Hr.CostCenter> CostCenters { get; }

    DbSet<JobFamily> JobFamilies { get; }

    DbSet<JobGrade> JobGrades { get; }

    DbSet<Job> Jobs { get; }

    DbSet<WorkforceEstablishment> WorkforceEstablishments { get; }

    DbSet<Position> Positions { get; }

    DbSet<GreenLand.Domain.Entities.Hr.Employee> Employees { get; }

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

    DbSet<PolicyDocument> PolicyDocuments { get; }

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

    DbSet<AttendancePeriod> AttendancePeriods { get; }

    DbSet<SkippedAttendanceRecalculation> SkippedAttendanceRecalculations { get; }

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

    DbSet<HrRequestType> HrRequestTypes { get; }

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

    DbSet<EmployeeDependent> EmployeeDependents { get; }

    DbSet<BenefitPlan> BenefitPlans { get; }

    DbSet<BenefitEnrollment> BenefitEnrollments { get; }

    DbSet<InsuranceProvider> InsuranceProviders { get; }

    DbSet<InsurancePlan> InsurancePlans { get; }

    DbSet<InsuranceEnrollment> InsuranceEnrollments { get; }

    DbSet<InsuranceEnrollmentDependent> InsuranceEnrollmentDependents { get; }

    DbSet<EmployeeLoan> EmployeeLoans { get; }

    DbSet<LoanLedgerEntry> LoanLedgerEntries { get; }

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

    DbSet<Account> Accounts { get; }

    DbSet<Currency> Currencies { get; }

    DbSet<ExchangeRate> ExchangeRates { get; }

    DbSet<CurrencyRevaluationEntry> CurrencyRevaluationEntries { get; }

    // Named BillingCostCenters, not CostCenters, because GreenLand.Domain.Entities.Hr.CostCenter
    // already claims that DbSet name below -- the two are deliberately separate entities (see
    // GreenLand.Domain.Entities.Billing.CostCenter's doc comment for why they aren't unified).
    DbSet<GreenLand.Domain.Entities.Billing.CostCenter> BillingCostCenters { get; }

    DbSet<ProfitCenter> ProfitCenters { get; }

    DbSet<PostingRule> PostingRules { get; }

    DbSet<AssetCategory> AssetCategories { get; }

    DbSet<AssetClass> AssetClasses { get; }

    DbSet<Company> Companies { get; }

    DbSet<WarehouseCompany> WarehouseCompanies { get; }

    DbSet<BillingDataScope> BillingDataScopes { get; }

    DbSet<Branch> Branches { get; }

    DbSet<Department> Departments { get; }

    DbSet<Project> Projects { get; }

    DbSet<BusinessUnit> BusinessUnits { get; }

    // Named BillingEmployees, not Employees, because GreenLand.Domain.Entities.Hr.Employee already
    // claims that DbSet name (see GreenLand.Domain.Entities.Billing.Employee's own doc comment for
    // why they aren't unified), matching the BillingCostCenters precedent.
    DbSet<GreenLand.Domain.Entities.Billing.Employee> BillingEmployees { get; }

    DbSet<SalesChannel> SalesChannels { get; }

    DbSet<Region> Regions { get; }

    DbSet<Contract> Contracts { get; }

    DbSet<CustomDimension> CustomDimensions { get; }

    DbSet<Customer> Customers { get; }

    DbSet<SalesInvoice> SalesInvoices { get; }

    DbSet<SalesInvoiceLine> SalesInvoiceLines { get; }

    DbSet<CustomerCreditNote> CustomerCreditNotes { get; }

    // Named BillingSuppliers, not Suppliers, because GreenLand.Domain.Entities.Inventory.Supplier
    // already claims that DbSet name above -- a Billing AP supplier and an Inventory procurement
    // supplier are deliberately separate entities (see GreenLand.Domain.Entities.Billing.Supplier's
    // doc comment for why they aren't unified), matching the BillingCostCenters precedent.
    DbSet<GreenLand.Domain.Entities.Billing.Supplier> BillingSuppliers { get; }

    DbSet<PurchaseInvoice> PurchaseInvoices { get; }

    DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines { get; }

    DbSet<SupplierDebitNote> SupplierDebitNotes { get; }

    DbSet<CustomerPayment> CustomerPayments { get; }

    DbSet<CustomerPaymentAllocation> CustomerPaymentAllocations { get; }

    DbSet<CustomerPaymentCreditApplication> CustomerPaymentCreditApplications { get; }

    DbSet<CustomerPaymentRefund> CustomerPaymentRefunds { get; }

    DbSet<SupplierPayment> SupplierPayments { get; }

    DbSet<SupplierPaymentAllocation> SupplierPaymentAllocations { get; }

    DbSet<SupplierPaymentCreditApplication> SupplierPaymentCreditApplications { get; }

    DbSet<SupplierPaymentRefund> SupplierPaymentRefunds { get; }

    DbSet<BankAccount> BankAccounts { get; }

    DbSet<BankTransaction> BankTransactions { get; }

    DbSet<BankReconciliation> BankReconciliations { get; }

    DbSet<BankStatementLine> BankStatementLines { get; }

    DbSet<BankStatementLineMatch> BankStatementLineMatches { get; }

    DbSet<PettyCashFund> PettyCashFunds { get; }

    DbSet<PettyCashTransaction> PettyCashTransactions { get; }

    DbSet<Cheque> Cheques { get; }

    DbSet<PriceList> PriceLists { get; }

    DbSet<PriceListLine> PriceListLines { get; }

    DbSet<Salesperson> Salespeople { get; }

    DbSet<FixedAsset> FixedAssets { get; }

    DbSet<DepreciationEntry> DepreciationEntries { get; }

    DbSet<AssetImpairment> AssetImpairments { get; }

    DbSet<RevaluationEntry> RevaluationEntries { get; }

    DbSet<FiscalYear> FiscalYears { get; }

    // Named BillingNumberingSequences, not NumberingSequences, because GreenLand.Domain.Entities.Hr
    // .NumberingSequence already claims that DbSet name below -- the two are deliberately separate
    // entities (Billing's own is scoped by fiscal year, not facility), the same reasoning
    // BillingCostCenters/BillingEmployees already document for their own HR namesakes.
    DbSet<GreenLand.Domain.Entities.Billing.NumberingSequence> BillingNumberingSequences { get; }

    DbSet<FiscalPeriod> FiscalPeriods { get; }

    DbSet<PeriodClosingChecklist> PeriodClosingChecklists { get; }

    DbSet<PeriodClosingChecklistItem> PeriodClosingChecklistItems { get; }

    DbSet<JournalEntry> JournalEntries { get; }

    DbSet<JournalEntryLine> JournalEntryLines { get; }

    DbSet<StaffingStandard> StaffingStandards { get; }

    DbSet<WorkloadAssessment> WorkloadAssessments { get; }

    DbSet<EmployeeAsset> EmployeeAssets { get; }

    DbSet<HrTicket> HrTickets { get; }

    DbSet<TicketComment> TicketComments { get; }

    DbSet<OffboardingCase> OffboardingCases { get; }

    DbSet<ResignationRequest> ResignationRequests { get; }

    DbSet<OffboardingClearance> OffboardingClearances { get; }

    DbSet<KnowledgeTransferTask> KnowledgeTransferTasks { get; }

    DbSet<ComplianceException> ComplianceExceptions { get; }

    DbSet<ServiceBreak> ServiceBreaks { get; }

    DbSet<BusinessRuleDefinition> BusinessRuleDefinitions { get; }

    DbSet<Notification> Notifications { get; }

    DbSet<FacilityBankAccount> FacilityBankAccounts { get; }

    // Fully qualified because GreenLand.Domain.Entities.Billing.NumberingSequence also exists now --
    // see BillingNumberingSequences' own comment for why they're separate entities.
    DbSet<GreenLand.Domain.Entities.Hr.NumberingSequence> NumberingSequences { get; }

    DbSet<EndOfServicePolicy> EndOfServicePolicies { get; }

    DbSet<SchedulingPolicy> SchedulingPolicies { get; }

    DbSet<WorkCalendar> WorkCalendars { get; }

    DbSet<WorkforcePlanningScenario> WorkforcePlanningScenarios { get; }

    DbSet<RecordRetentionPolicy> RecordRetentionPolicies { get; }

    DbSet<LegalHold> LegalHolds { get; }

    DbSet<WorkAuthorization> WorkAuthorizations { get; }

    DbSet<Committee> Committees { get; }

    DbSet<CommitteeMember> CommitteeMembers { get; }

    DbSet<CommitteeMeeting> CommitteeMeetings { get; }

    DbSet<CommitteeMeetingAttendee> CommitteeMeetingAttendees { get; }

    DbSet<CommitteeDecision> CommitteeDecisions { get; }

    DbSet<CommitteeAgendaItem> CommitteeAgendaItems { get; }

    DbSet<Survey> Surveys { get; }

    DbSet<SurveyQuestion> SurveyQuestions { get; }

    DbSet<SurveyResponse> SurveyResponses { get; }

    DbSet<SurveyAnswer> SurveyAnswers { get; }

    DbSet<EmployeePreference> EmployeePreferences { get; }

    DbSet<EmployeePreferredShift> EmployeePreferredShifts { get; }

    DbSet<EmployeeUnavailablePeriod> EmployeeUnavailablePeriods { get; }

    DbSet<EmployeePreferredDayOff> EmployeePreferredDaysOff { get; }

    DbSet<StaffingPool> StaffingPools { get; }

    DbSet<StaffingPoolMember> StaffingPoolMembers { get; }

    DbSet<StaffingPoolEligibleDepartment> StaffingPoolEligibleDepartments { get; }

    DbSet<GreenLand.Domain.Entities.Workflow.WorkflowDefinition> PlatformWorkflowDefinitions { get; }

    DbSet<Budget> Budgets { get; }

    DbSet<BudgetLine> BudgetLines { get; }

    DbSet<TaxCode> TaxCodes { get; }

    DbSet<TaxTransaction> TaxTransactions { get; }

    DbSet<TaxGroup> TaxGroups { get; }

    DbSet<TaxGroupMember> TaxGroupMembers { get; }

    DbSet<DiscountRuleSet> DiscountRuleSets { get; }

    DbSet<DiscountRule> DiscountRules { get; }

    DbSet<DiscountCalculationPolicy> DiscountCalculationPolicies { get; }

    DbSet<CreditControlPolicy> CreditControlPolicies { get; }

    DbSet<CreditLimitApproval> CreditLimitApprovals { get; }

    DbSet<SalesControlPolicy> SalesControlPolicies { get; }

    DbSet<ItemSalesControl> ItemSalesControls { get; }

    DbSet<SalesControlApproval> SalesControlApprovals { get; }

    DbSet<RoundingPolicy> RoundingPolicies { get; }

    DbSet<RecurringJournalTemplate> RecurringJournalTemplates { get; }

    DbSet<IntercompanyTransaction> IntercompanyTransactions { get; }

    DbSet<RecurringJournalTemplateLine> RecurringJournalTemplateLines { get; }

    DbSet<RecurringJournalRun> RecurringJournalRuns { get; }

    DbSet<RecurringSalesInvoice> RecurringSalesInvoices { get; }

    DbSet<RecurringSalesInvoiceLine> RecurringSalesInvoiceLines { get; }

    DbSet<RecurringSalesInvoiceRun> RecurringSalesInvoiceRuns { get; }

    DbSet<LandedCostAllocation> LandedCostAllocations { get; }

    DbSet<LandedCostReceiptLine> LandedCostReceiptLines { get; }

    DbSet<LandedCostCharge> LandedCostCharges { get; }

    DbSet<Quotation> Quotations { get; }

    DbSet<QuotationLine> QuotationLines { get; }

    DbSet<SalesOrder> SalesOrders { get; }

    DbSet<SalesOrderLine> SalesOrderLines { get; }

    DbSet<DeliveryNote> DeliveryNotes { get; }

    DbSet<DeliveryNoteLine> DeliveryNoteLines { get; }

    DbSet<SalesReturn> SalesReturns { get; }

    DbSet<SalesReturnLine> SalesReturnLines { get; }

    DbSet<CustomerGroup> CustomerGroups { get; }

    DbSet<SalesTarget> SalesTargets { get; }

    DbSet<CommissionRule> CommissionRules { get; }

    DbSet<SalesTerritory> SalesTerritories { get; }

    DbSet<SalesTeam> SalesTeams { get; }

    DbSet<WorkflowDefinitionVersion> WorkflowDefinitionVersions { get; }

    DbSet<GreenLand.Domain.Entities.Workflow.WorkflowInstance> PlatformWorkflowInstances { get; }

    DbSet<GreenLand.Domain.Entities.Workflow.WorkflowStepInstance> PlatformWorkflowStepInstances { get; }

    DbSet<WorkflowTask> WorkflowTasks { get; }

    DbSet<QueueTask> QueueTasks { get; }

    DbSet<WorkflowApprovalDecision> WorkflowApprovalDecisions { get; }

    DbSet<WorkflowAuditEvent> WorkflowAuditEvents { get; }

    DbSet<WorkflowNotification> WorkflowNotifications { get; }

    DbSet<WorkflowTimer> WorkflowTimers { get; }

    DbSet<WorkflowTaskComment> WorkflowTaskComments { get; }

    DbSet<GreenLand.Domain.Entities.Workflow.WorkflowDelegation> PlatformWorkflowDelegations { get; }

    DbSet<WorkflowNotificationTemplate> WorkflowNotificationTemplates { get; }

    DbSet<WorkflowNotificationTemplateVersion> WorkflowNotificationTemplateVersions { get; }

    DbSet<WorkflowNotificationDelivery> WorkflowNotificationDeliveries { get; }

    DbSet<WorkflowNotificationPreference> WorkflowNotificationPreferences { get; }

    /// <summary>Per-user saved filter sets for the reports hub (HIS-069).</summary>
    DbSet<SavedReportFilter> SavedReportFilters { get; }

    /// <summary>Per-user theme and density (HIS-070).</summary>
    DbSet<UserUiPreference> UserUiPreferences { get; }

    DbSet<WorkflowEntityType> WorkflowEntityTypes { get; }

    DbSet<ClinicalCatalog> ClinicalCatalogs { get; }

    DbSet<ClinicalCatalogItem> ClinicalCatalogItems { get; }

    DbSet<FrequencyDefinition> FrequencyDefinitions { get; }

    DbSet<DiagnosisDefinition> DiagnosisDefinitions { get; }

    DbSet<MedicationDefinition> MedicationDefinitions { get; }

    DbSet<ProcedureDefinition> ProcedureDefinitions { get; }

    DbSet<LabTestDefinition> LabTestDefinitions { get; }

    DbSet<RadiologyStudyDefinition> RadiologyStudyDefinitions { get; }

    DbSet<Ward> Wards { get; }

    DbSet<Room> Rooms { get; }

    DbSet<FacilityBuilding> FacilityBuildings { get; }

    DbSet<FacilityFloor> FacilityFloors { get; }

    DbSet<FacilitySpace> FacilitySpaces { get; }

    DbSet<Bed> Beds { get; }

    DbSet<Admission> Admissions { get; }

    DbSet<AdmissionTransfer> AdmissionTransfers { get; }

    DbSet<MedicationAdministration> MedicationAdministrations { get; }

    DbSet<ProcedureRecord> ProcedureRecords { get; }

    DbSet<Immunization> Immunizations { get; }

    DbSet<PatientDevice> PatientDevices { get; }

    DbSet<PatientConsent> PatientConsents { get; }

    DbSet<FollowUp> FollowUps { get; }

    DbSet<NursingTaskTypeSetting> NursingTaskTypeSettings { get; }

    DbSet<OutcomeMeasure> OutcomeMeasures { get; }

    DbSet<PhysiotherapyAssessment> PhysiotherapyAssessments { get; }

    DbSet<OutcomeMeasureResponse> OutcomeMeasureResponses { get; }

    DbSet<OutcomeInstrumentSetting> OutcomeInstrumentSettings { get; }

    DbSet<ClinicSchedule> ClinicSchedules { get; }

    DbSet<Appointment> Appointments { get; }

    DbSet<AppointmentReminder> AppointmentReminders { get; }

    DbSet<AppointmentReminderSettings> AppointmentReminderSettings { get; }

    DbSet<ClinicQueueEntry> ClinicQueueEntries { get; }

    DbSet<BillableService> BillableServices { get; }

    DbSet<PatientCharge> PatientCharges { get; }

    DbSet<PatientChargePolicy> PatientChargePolicies { get; }

    DbSet<InsurancePayer> InsurancePayers { get; }

    DbSet<PayerPlan> PayerPlans { get; }

    DbSet<PayerPlanCoverage> PayerPlanCoverages { get; }

    DbSet<PatientInsurance> PatientInsurances { get; }

    DbSet<InsuranceClaimBatch> InsuranceClaimBatches { get; }

    DbSet<DischargeSummary> DischargeSummaries { get; }

    DbSet<TriageAssessment> TriageAssessments { get; }

    DbSet<Accrual> Accruals { get; }

    DbSet<PrepaidSchedule> PrepaidSchedules { get; }

    DbSet<PrepaidScheduleLine> PrepaidScheduleLines { get; }

    DbSet<OrderSet> OrderSets { get; }

    DbSet<OrderSetItem> OrderSetItems { get; }

    DbSet<ClinicianOrderFavourite> ClinicianOrderFavourites { get; }

    DbSet<SurgeryCase> SurgeryCases { get; }

    DbSet<AnaesthesiaRecord> AnaesthesiaRecords { get; }

    DbSet<AnaesthesiaEvent> AnaesthesiaEvents { get; }

    DbSet<NursingHandover> NursingHandovers { get; }

    DbSet<RecordCorrectionRequest> RecordCorrectionRequests { get; }

    DbSet<DrugInteractionRule> DrugInteractionRules { get; }

    DbSet<AllergyCrossReactivityRule> AllergyCrossReactivityRules { get; }

    DbSet<MedicationDoseRule> MedicationDoseRules { get; }

    DbSet<DecisionSupportImportBatch> DecisionSupportImportBatches { get; }

    DbSet<GrowthReference> GrowthReferences { get; }

    DbSet<PatientMergeRequest> PatientMergeRequests { get; }

    DbSet<PacsConfiguration> PacsConfigurations { get; }

    DbSet<LaborRecord> LaborRecords { get; }

    DbSet<LaborObservation> LaborObservations { get; }

    DbSet<DeliveryRecord> DeliveryRecords { get; }

    DbSet<NewbornRecord> NewbornRecords { get; }

    DbSet<EarlyWarningBand> EarlyWarningBands { get; }

    /// <summary>Which bundled reference datasets are loaded, at which version, and from where.</summary>
    DbSet<ReferenceDatasetLoad> ReferenceDatasetLoads { get; }

    DbSet<PharmacyLocation> PharmacyLocations { get; }

    DbSet<MedicationConcept> MedicationConcepts { get; }

    DbSet<MedicationConceptIngredient> MedicationConceptIngredients { get; }

    DbSet<MedicationConceptRoute> MedicationConceptRoutes { get; }

    DbSet<MedicationSynonym> MedicationSynonyms { get; }

    DbSet<MedicationProduct> MedicationProducts { get; }
    DbSet<MedicationSubstitutionGroup> MedicationSubstitutionGroups { get; }

    DbSet<MedicationProductFacilityPreference> MedicationProductFacilityPreferences { get; }

    DbSet<PharmacyStockWorklistItem> PharmacyStockWorklistItems { get; }

    DbSet<PharmacyReplenishmentRecommendation> PharmacyReplenishmentRecommendations { get; }

    DbSet<PharmaceuticalAcceptance> PharmaceuticalAcceptances { get; }

    DbSet<PharmacyLabelTemplate> PharmacyLabelTemplates { get; }

    DbSet<LabelPrintRecord> LabelPrintRecords { get; }

    DbSet<OutpatientDispensingPolicy> OutpatientDispensingPolicies { get; }

    DbSet<OutpatientPrescription> OutpatientPrescriptions { get; }

    DbSet<OutpatientPrescriptionFill> OutpatientPrescriptionFills { get; }

    DbSet<PickupTicket> PickupTickets { get; }

    DbSet<DispenseHandover> DispenseHandovers { get; }

    DbSet<CounselingRecord> CounselingRecords { get; }

    DbSet<CounselingTopicCovered> CounselingTopicsCovered { get; }

    DbSet<CounselingPolicy> CounselingPolicies { get; }

    DbSet<PharmacyAuthorizationRequest> PharmacyAuthorizationRequests { get; }

    DbSet<LasaGroup> LasaGroups { get; }

    DbSet<LasaGroupMember> LasaGroupMembers { get; }

    DbSet<HighAlertPolicy> HighAlertPolicies { get; }

    DbSet<HighAlertOverride> HighAlertOverrides { get; }

    DbSet<CdsRule> CdsRules { get; }

    DbSet<VerificationRuleEvaluation> VerificationRuleEvaluations { get; }

    DbSet<CdsDemotionProposal> CdsDemotionProposals { get; }

    DbSet<CaseSupply> CaseSupplies { get; }

    DbSet<CaseSupplyLine> CaseSupplyLines { get; }

    DbSet<DestructionBatch> DestructionBatches { get; }

    DbSet<DestructionBatchLine> DestructionBatchLines { get; }

    DbSet<PatientParameterFreshnessPolicy> PatientParameterFreshnessPolicies { get; }

    DbSet<DoseCalculation> DoseCalculations { get; }

    DbSet<AntimicrobialCourse> AntimicrobialCourses { get; }

    DbSet<AntimicrobialPolicy> AntimicrobialPolicies { get; }

    DbSet<ControlledAuthorization> ControlledAuthorizations { get; }

    DbSet<ControlledDestruction> ControlledDestructions { get; }

    DbSet<ControlledAccessRecord> ControlledAccessRecords { get; }

    DbSet<PharmacyLocationHours> PharmacyLocationHours { get; }

    DbSet<RoutingRule> RoutingRules { get; }

    DbSet<AfterHoursEvent> AfterHoursEvents { get; }

    DbSet<PharmacyAttachment> PharmacyAttachments { get; }

    DbSet<PharmacyAttachmentDownload> PharmacyAttachmentDownloads { get; }

    DbSet<ReturnEligibilityPolicy> ReturnEligibilityPolicies { get; }

    DbSet<DoseDisposition> DoseDispositions { get; }

    DbSet<FirstDoseTracking> FirstDoseTrackings { get; }

    DbSet<PharmacyReconciliationReview> PharmacyReconciliationReviews { get; }

    DbSet<PharmacyReconciliationItem> PharmacyReconciliationItems { get; }

    DbSet<PharmacyDischargePlan> PharmacyDischargePlans { get; }

    DbSet<PharmacyDischargeLine> PharmacyDischargeLines { get; }

    DbSet<SubstitutionRule> SubstitutionRules { get; }

    DbSet<SubstitutionAcknowledgement> SubstitutionAcknowledgements { get; }

    DbSet<PharmacyPermissionSuspension> PharmacyPermissionSuspensions { get; }

    DbSet<PharmacyBreakGlassAccess> PharmacyBreakGlassAccesses { get; }


    DbSet<ColdChainReview> ColdChainReviews { get; }

    DbSet<ColdChainReviewLot> ColdChainReviewLots { get; }

    DbSet<ColdChainHandoff> ColdChainHandoffs { get; }

    DbSet<MedicationKitTemplate> MedicationKitTemplates { get; }

    DbSet<MedicationKitTemplateLine> MedicationKitTemplateLines { get; }

    DbSet<MedicationKit> MedicationKits { get; }

    DbSet<MedicationKitComponent> MedicationKitComponents { get; }

    DbSet<FloorStockList> FloorStockLists { get; }

    DbSet<FloorStockListLine> FloorStockListLines { get; }

    DbSet<FloorStockReplenishment> FloorStockReplenishments { get; }

    DbSet<FloorStockReplenishmentLine> FloorStockReplenishmentLines { get; }

    DbSet<PharmaceuticalAcceptancePolicy> PharmaceuticalAcceptancePolicies { get; }

    DbSet<LotSelectionPolicy> LotSelectionPolicies { get; }

    DbSet<PharmacyReservationPolicy> PharmacyReservationPolicies { get; }


    DbSet<FormularyEntry> FormularyEntries { get; }

    DbSet<FormularyRestriction> FormularyRestrictions { get; }

    DbSet<MedicationAlternative> MedicationAlternatives { get; }
    DbSet<PharmacyOrder> PharmacyOrders { get; }

    DbSet<PharmacyVerification> PharmacyVerifications { get; }

    DbSet<VerificationIssue> VerificationIssues { get; }

    DbSet<PrescriberClarification> PrescriberClarifications { get; }

    DbSet<Dispense> Dispenses { get; }

    DbSet<DispenseLine> DispenseLines { get; }

    DbSet<LotAllocation> DispenseLineLotAllocations { get; }
    DbSet<PharmacyReturn> PharmacyReturns { get; }

    DbSet<PharmacyReturnLine> PharmacyReturnLines { get; }
    DbSet<ClinicalPharmacyIntervention> ClinicalPharmacyInterventions { get; }

    DbSet<ControlledDrugRegisterEntry> ControlledDrugRegisterEntries { get; }

    DbSet<ControlledDrugReconciliation> ControlledDrugReconciliations { get; }

    DbSet<ControlledDrugDiscrepancy> ControlledDrugDiscrepancies { get; }
    DbSet<CompoundingFormula> CompoundingFormulas { get; }

    DbSet<CompoundingFormulaVersion> CompoundingFormulaVersions { get; }

    DbSet<CompoundingFormulaIngredient> CompoundingFormulaIngredients { get; }

    DbSet<CompoundingOrder> CompoundingOrders { get; }

    DbSet<CompoundedPreparation> CompoundedPreparations { get; }

    DbSet<CompoundingIngredientUse> CompoundingIngredientUses { get; }

    DbSet<PreparationClinicalContext> PreparationClinicalContexts { get; }

    DbSet<PreparationLabValue> PreparationLabValues { get; }

    DbSet<PreparationSafetyCheck> PreparationSafetyChecks { get; }

    DbSet<PreparationVerificationCheck> PreparationVerificationChecks { get; }

    DbSet<PatientLeaflet> PatientLeaflets { get; }

    DbSet<PatientLeafletVersion> PatientLeafletVersions { get; }

    DbSet<InterchangeCondition> InterchangeConditions { get; }

    DbSet<InterchangeDoseMapping> InterchangeDoseMappings { get; }

    DbSet<InterchangeApplication> InterchangeApplications { get; }

    DbSet<PharmacyDevice> PharmacyDevices { get; }

    DbSet<PharmacyDeviceCommand> PharmacyDeviceCommands { get; }

    DbSet<NutritionSafetyLimit> NutritionSafetyLimits { get; }

    DbSet<PreparationNutritionFactor> PreparationNutritionFactors { get; }

    DbSet<OncologyProtocol> OncologyProtocols { get; }

    DbSet<OncologyProtocolVersion> OncologyProtocolVersions { get; }

    DbSet<OncologyProtocolDay> OncologyProtocolDays { get; }

    DbSet<OncologyProtocolDoseBand> OncologyProtocolDoseBands { get; }

    DbSet<OncologyDoseBandCheck> OncologyDoseBandChecks { get; }

    DbSet<CleanRoomWorkArea> CleanRoomWorkAreas { get; }

    DbSet<EnvironmentalLimit> EnvironmentalLimits { get; }

    DbSet<EnvironmentalReading> EnvironmentalReadings { get; }

    DbSet<EnvironmentalReadingValue> EnvironmentalReadingValues { get; }

    DbSet<EnvironmentalExcursion> EnvironmentalExcursions { get; }

    DbSet<EnvironmentalExcursionPreparation> EnvironmentalExcursionPreparations { get; }

    DbSet<NutritionComponentProfile> NutritionComponentProfiles { get; }

    DbSet<NutritionOrderComponent> NutritionOrderComponents { get; }

    DbSet<MedicationShortage> MedicationShortages { get; }

    DbSet<RecallFollowUp> RecallFollowUps { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Detaches every currently tracked entity. Needed by callers that invoke more than one
    /// command handler against the *same* entity within a single logical operation (e.g.
    /// <c>ApplyPayrollWorkflowOutcomeHandler</c> replaying two sequential approval decisions) --
    /// <c>GenericRepository&lt;T&gt;.GetByIdAsync</c> always reads
    /// with <c>AsNoTracking()</c>, so a second handler's own <c>Update()</c> call on a freshly-read instance
    /// throws "already tracked" against the first handler's still-tracked, already-saved instance unless the
    /// tracker is cleared in between.</summary>
    void DetachAllTracked();
}
