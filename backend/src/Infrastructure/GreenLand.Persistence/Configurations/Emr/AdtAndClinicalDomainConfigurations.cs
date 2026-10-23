using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

// Configurations for the P3 clinical domains (ADT §8, MAR §32, procedures §38, triage §44,
// immunizations §48, devices §51, consents §55, discharge §57-58, follow-ups §59) — kept in one
// file the same way ClinicalReferenceConfigurations groups the reference foundation.

public sealed class WardConfiguration : IEntityTypeConfiguration<Ward>
{
    public void Configure(EntityTypeBuilder<Ward> builder)
    {
        builder.ToTable("Wards", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
        builder.Property(x => x.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ChargeNurseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("Rooms", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
        builder.Property(x => x.NameEn).HasMaxLength(200);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.WardId, x.Code }).IsUnique();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class BedConfiguration : IEntityTypeConfiguration<Bed>
{
    public void Configure(EntityTypeBuilder<Bed> builder)
    {
        builder.ToTable("Beds", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.RoomId, x.Code }).IsUnique();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class AdmissionConfiguration : IEntityTypeConfiguration<Admission>
{
    public void Configure(EntityTypeBuilder<Admission> builder)
    {
        builder.ToTable("Admissions", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AdmissionType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Source).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.DischargeDisposition).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.AdmittingDiagnosisText).HasMaxLength(500);
        builder.Property(x => x.CancellationReason).HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AdmittingProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ResponsibleProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiagnosisDefinition>().WithMany().HasForeignKey(x => x.AdmittingDiagnosisId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Bed>().WithMany().HasForeignKey(x => x.BedId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PatientId, x.Status });
        builder.HasIndex(x => x.BedId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class AdmissionTransferConfiguration : IEntityTypeConfiguration<AdmissionTransfer>
{
    public void Configure(EntityTypeBuilder<AdmissionTransfer> builder)
    {
        builder.ToTable("AdmissionTransfers", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TransferType).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Reason).HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Admission>().WithMany().HasForeignKey(x => x.AdmissionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.AdmissionId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class MedicationAdministrationConfiguration : IEntityTypeConfiguration<MedicationAdministration>
{
    public void Configure(EntityTypeBuilder<MedicationAdministration> builder)
    {
        builder.ToTable("MedicationAdministrations", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MedicationName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.Dose).HasMaxLength(100);
        builder.Property(x => x.Route).HasMaxLength(50);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.NotGivenReason).HasMaxLength(1000);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationOrder>().WithMany().HasForeignKey(x => x.MedicationOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.NotGivenReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PatientId, x.Status });
        builder.HasIndex(x => x.MedicationOrderId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class ProcedureRecordConfiguration : IEntityTypeConfiguration<ProcedureRecord>
{
    public void Configure(EntityTypeBuilder<ProcedureRecord> builder)
    {
        builder.ToTable("ProcedureRecords", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ProcedureName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.Indication).HasMaxLength(1000);
        builder.Property(x => x.Location).HasMaxLength(200);
        builder.Property(x => x.Assistants).HasMaxLength(500);
        builder.Property(x => x.Findings).HasMaxLength(4000);
        builder.Property(x => x.Complications).HasMaxLength(2000);
        builder.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.MaterialsUsed).HasMaxLength(2000);
        builder.Property(x => x.Notes).HasMaxLength(4000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalOrder>().WithMany().HasForeignKey(x => x.ClinicalOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProcedureDefinition>().WithMany().HasForeignKey(x => x.ProcedureDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiagnosisDefinition>().WithMany().HasForeignKey(x => x.IndicationDiagnosisId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class ImmunizationConfiguration : IEntityTypeConfiguration<Immunization>
{
    public void Configure(EntityTypeBuilder<Immunization> builder)
    {
        builder.ToTable("Immunizations", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.VaccineName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.DoseValue).HasPrecision(18, 4);
        builder.Property(x => x.Dose).HasMaxLength(100);
        builder.Property(x => x.Route).HasMaxLength(100);
        builder.Property(x => x.Site).HasMaxLength(200);
        builder.Property(x => x.Manufacturer).HasMaxLength(200);
        builder.Property(x => x.BatchNumber).HasMaxLength(100);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.VaccineItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.RouteItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DoseUnitItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.SiteItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PatientDeviceConfiguration : IEntityTypeConfiguration<PatientDevice>
{
    public void Configure(EntityTypeBuilder<PatientDevice> builder)
    {
        builder.ToTable("PatientDevices", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DeviceTypeName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.Manufacturer).HasMaxLength(200);
        builder.Property(x => x.Model).HasMaxLength(200);
        builder.Property(x => x.SerialNumber).HasMaxLength(100);
        builder.Property(x => x.LotNumber).HasMaxLength(100);
        builder.Property(x => x.ImplantLocation).HasMaxLength(300);
        builder.Property(x => x.RemovalReason).HasMaxLength(1000);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DeviceTypeItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AnatomicalStructure>().WithMany().HasForeignKey(x => x.AnatomicalStructureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.SurgeonId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PatientConsentConfiguration : IEntityTypeConfiguration<PatientConsent>
{
    public void Configure(EntityTypeBuilder<PatientConsent> builder)
    {
        builder.ToTable("PatientConsents", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ConsentTypeName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.GivenBy).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.GuardianName).HasMaxLength(200);
        builder.Property(x => x.WitnessName).HasMaxLength(200);
        builder.Property(x => x.SignatureReference).HasMaxLength(500);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ConsentTypeItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PatientId, x.Status });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class FollowUpConfiguration : IEntityTypeConfiguration<FollowUp>
{
    public void Configure(EntityTypeBuilder<FollowUp> builder)
    {
        builder.ToTable("FollowUps", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Specialty).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Reason).HasMaxLength(1000);
        builder.Property(x => x.Instructions).HasMaxLength(2000);
        builder.Property(x => x.AppointmentReference).HasMaxLength(200);
        builder.Property(x => x.RequiredOutcomeInstrumentCodes).HasMaxLength(200);
        builder.Ignore(x => x.RequiredOutcomeInstruments);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.SpecialtyItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ResponsibleProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Appointment>().WithMany().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);

        // One follow-up per appointment.
        builder.HasIndex(x => x.AppointmentId).IsUnique().HasFilter("\"AppointmentId\" IS NOT NULL AND \"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PatientId, x.Status });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class DischargeSummaryConfiguration : IEntityTypeConfiguration<DischargeSummary>
{
    public void Configure(EntityTypeBuilder<DischargeSummary> builder)
    {
        builder.ToTable("DischargeSummaries", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AdmissionReason).HasMaxLength(1000);
        builder.Property(x => x.AdmissionDiagnosisText).HasMaxLength(500);
        builder.Property(x => x.FinalDiagnosisText).HasMaxLength(500);
        builder.Property(x => x.RelevantHistory).HasMaxLength(4000);
        builder.Property(x => x.KeyFindings).HasMaxLength(4000);
        builder.Property(x => x.ProceduresSummary).HasMaxLength(4000);
        builder.Property(x => x.SurgerySummary).HasMaxLength(4000);
        builder.Property(x => x.LaboratorySummary).HasMaxLength(4000);
        builder.Property(x => x.RadiologySummary).HasMaxLength(4000);
        builder.Property(x => x.HospitalCourse).HasMaxLength(8000);
        builder.Property(x => x.ConditionAtDischarge).HasMaxLength(2000);
        builder.Property(x => x.DischargeMedications).HasMaxLength(4000);
        builder.Property(x => x.FollowUpInstructions).HasMaxLength(4000);
        builder.Property(x => x.Diet).HasMaxLength(1000);
        builder.Property(x => x.Activity).HasMaxLength(1000);
        builder.Property(x => x.WarningSigns).HasMaxLength(2000);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Admission>().WithMany().HasForeignKey(x => x.AdmissionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiagnosisDefinition>().WithMany().HasForeignKey(x => x.FinalDiagnosisId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PreparedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.FinalizedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.EncounterId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class TriageAssessmentConfiguration : IEntityTypeConfiguration<TriageAssessment>
{
    public void Configure(EntityTypeBuilder<TriageAssessment> builder)
    {
        builder.ToTable("TriageAssessments", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PresentingComplaint).IsRequired().HasMaxLength(500);
        builder.Property(x => x.ConsciousnessLevel).HasMaxLength(200);
        builder.Property(x => x.ImmediateRisks).HasMaxLength(2000);
        builder.Property(x => x.IsolationReason).HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.PresentingComplaintItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ConsciousnessLevelItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VitalSigns>().WithMany().HasForeignKey(x => x.VitalSignsId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.TriagedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PatientId, x.EncounterId });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class NursingTaskTypeSettingConfiguration : IEntityTypeConfiguration<NursingTaskTypeSetting>
{
    public void Configure(EntityTypeBuilder<NursingTaskTypeSetting> builder)
    {
        builder.ToTable("NursingTaskTypeSettings", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.TaskTypeItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.TaskTypeItemId).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}
