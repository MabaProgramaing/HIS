using System.Reflection;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    public DbSet<AppUser> AppUsers => Set<AppUser>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<MfaRecoveryCode> MfaRecoveryCodes => Set<MfaRecoveryCode>();

    public DbSet<WebAuthnCredential> WebAuthnCredentials => Set<WebAuthnCredential>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<Item> Items => Set<Item>();

    public DbSet<ItemCategory> ItemCategories => Set<ItemCategory>();

    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<WarehouseLocation> WarehouseLocations => Set<WarehouseLocation>();

    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();

    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();

    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();

    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();

    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();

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

    public DbSet<CostCenter> CostCenters => Set<CostCenter>();

    public DbSet<JobFamily> JobFamilies => Set<JobFamily>();

    public DbSet<JobGrade> JobGrades => Set<JobGrade>();

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<WorkforceEstablishment> WorkforceEstablishments => Set<WorkforceEstablishment>();

    public DbSet<Position> Positions => Set<Position>();

    public DbSet<Employee> Employees => Set<Employee>();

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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(AuditableEntity).IsAssignableFrom(entityType.ClrType))
                continue;

            modelBuilder.Entity(entityType.ClrType)
                .HasQueryFilter(SoftDeleteFilterFactory.Build(entityType.ClrType));
        }
    }

    async Task<int> IApplicationDbContext.SaveChangesAsync(CancellationToken cancellationToken) =>
        await base.SaveChangesAsync(cancellationToken);
}
