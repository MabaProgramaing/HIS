using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<AppUser> AppUsers { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<Role> Roles { get; }

    DbSet<Permission> Permissions { get; }

    DbSet<AuditEvent> AuditEvents { get; }

    DbSet<MfaRecoveryCode> MfaRecoveryCodes { get; }

    DbSet<WebAuthnCredential> WebAuthnCredentials { get; }

    DbSet<Session> Sessions { get; }

    DbSet<Item> Items { get; }

    DbSet<ItemCategory> ItemCategories { get; }

    DbSet<UnitOfMeasure> UnitsOfMeasure { get; }

    DbSet<Warehouse> Warehouses { get; }

    DbSet<WarehouseLocation> WarehouseLocations { get; }

    DbSet<InventoryTransaction> InventoryTransactions { get; }

    DbSet<Supplier> Suppliers { get; }

    DbSet<PurchaseOrder> PurchaseOrders { get; }

    DbSet<PurchaseOrderLine> PurchaseOrderLines { get; }

    DbSet<GoodsReceipt> GoodsReceipts { get; }

    DbSet<GoodsReceiptLine> GoodsReceiptLines { get; }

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

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
