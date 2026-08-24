using System.Reflection;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;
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
