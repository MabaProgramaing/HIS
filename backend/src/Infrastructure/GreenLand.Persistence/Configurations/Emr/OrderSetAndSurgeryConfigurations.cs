using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

// Configurations for order sets and clinician favourites (spec §23, §58) and the operative and
// anaesthesia record (spec §29, §30) -- grouped in one file the same way
// AdtAndClinicalDomainConfigurations groups the P3 clinical domains.

public sealed class OrderSetConfiguration : IEntityTypeConfiguration<OrderSet>
{
    public void Configure(EntityTypeBuilder<OrderSet> builder)
    {
        builder.ToTable("OrderSets", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.Specialty).HasMaxLength(200);
        builder.Property(x => x.Indication).HasMaxLength(500);
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.SpecialtyItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiagnosisDefinition>().WithMany().HasForeignKey(x => x.IndicationDiagnosisId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrderSet>().WithMany().HasForeignKey(x => x.SupersedesOrderSetId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.Name, x.Version }).IsUnique();
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class OrderSetItemConfiguration : IEntityTypeConfiguration<OrderSetItem>
{
    public void Configure(EntityTypeBuilder<OrderSetItem> builder)
    {
        builder.ToTable("OrderSetItems", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrderType).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.OrderableName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.DefaultPriority).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.DefaultInstructions).HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<LabTestDefinition>().WithMany().HasForeignKey(x => x.LabTestDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RadiologyStudyDefinition>().WithMany().HasForeignKey(x => x.RadiologyStudyDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProcedureDefinition>().WithMany().HasForeignKey(x => x.ProcedureDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrderSet>().WithMany().HasForeignKey(x => x.OrderSetId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.OrderSetId, x.DisplayOrder });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class ClinicianOrderFavouriteConfiguration : IEntityTypeConfiguration<ClinicianOrderFavourite>
{
    public void Configure(EntityTypeBuilder<ClinicianOrderFavourite> builder)
    {
        builder.ToTable("ClinicianOrderFavourites", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrderType).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.OrderableName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.DefaultPriority).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.DefaultInstructions).HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ClinicianId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<LabTestDefinition>().WithMany().HasForeignKey(x => x.LabTestDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RadiologyStudyDefinition>().WithMany().HasForeignKey(x => x.RadiologyStudyDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProcedureDefinition>().WithMany().HasForeignKey(x => x.ProcedureDefinitionId).OnDelete(DeleteBehavior.Restrict);

        // One clinician cannot pin the same orderable twice.
        builder.HasIndex(x => new { x.ClinicianId, x.OrderType, x.OrderableName }).IsUnique();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class SurgeryCaseConfiguration : IEntityTypeConfiguration<SurgeryCase>
{
    public void Configure(EntityTypeBuilder<SurgeryCase> builder)
    {
        builder.ToTable("SurgeryCases", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PlannedProcedureName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.PerformedProcedureName).HasMaxLength(300);
        builder.Property(x => x.PreOperativeDiagnosisText).HasMaxLength(500);
        builder.Property(x => x.PostOperativeDiagnosisText).HasMaxLength(500);
        builder.Property(x => x.Assistants).HasMaxLength(500);
        builder.Property(x => x.Laterality).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.AnatomicalSite).HasMaxLength(200);
        builder.Property(x => x.TheatreLocation).HasMaxLength(200);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.AsaClassification).HasMaxLength(100);
        builder.Property(x => x.PreOperativeAssessment).HasMaxLength(4000);
        builder.Property(x => x.PreOperativeRisks).HasMaxLength(2000);
        builder.Property(x => x.OperativeFindings).HasMaxLength(4000);
        builder.Property(x => x.ImplantsUsed).HasMaxLength(2000);
        builder.Property(x => x.MaterialsUsed).HasMaxLength(2000);
        builder.Property(x => x.EstimatedBloodLoss).HasMaxLength(100);
        builder.Property(x => x.IntraOperativeComplications).HasMaxLength(2000);
        builder.Property(x => x.RecoveryNotes).HasMaxLength(4000);
        builder.Property(x => x.PostOperativeInstructions).HasMaxLength(4000);
        builder.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.OperativeReport).HasMaxLength(16000);
        builder.Property(x => x.CancellationReason).HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Admission>().WithMany().HasForeignKey(x => x.AdmissionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PrimarySurgeonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProcedureDefinition>().WithMany().HasForeignKey(x => x.PlannedProcedureDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProcedureDefinition>().WithMany().HasForeignKey(x => x.PerformedProcedureDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiagnosisDefinition>().WithMany().HasForeignKey(x => x.PreOperativeDiagnosisId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiagnosisDefinition>().WithMany().HasForeignKey(x => x.PostOperativeDiagnosisId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.AnatomicalSiteItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.AsaClassificationItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PatientConsent>().WithMany().HasForeignKey(x => x.ConsentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PatientId, x.ScheduledFor });
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class AnaesthesiaRecordConfiguration : IEntityTypeConfiguration<AnaesthesiaRecord>
{
    public void Configure(EntityTypeBuilder<AnaesthesiaRecord> builder)
    {
        builder.ToTable("AnaesthesiaRecords", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AnaesthesiaType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.AsaClassification).HasMaxLength(100);
        builder.Property(x => x.AirwayAssessment).HasMaxLength(500);
        builder.Property(x => x.RelevantHistory).HasMaxLength(4000);
        builder.Property(x => x.FastingStatus).HasMaxLength(200);
        builder.Property(x => x.AnaesthesiaPlan).HasMaxLength(4000);
        builder.Property(x => x.IdentifiedRisks).HasMaxLength(2000);
        builder.Property(x => x.MonitoringUsed).HasMaxLength(1000);
        builder.Property(x => x.RecoveryNotes).HasMaxLength(4000);
        builder.Property(x => x.PostAnaestheticInstructions).HasMaxLength(4000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<SurgeryCase>().WithMany().HasForeignKey(x => x.SurgeryCaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AnaesthetistId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.AsaClassificationItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.AirwayAssessmentItemId).OnDelete(DeleteBehavior.Restrict);

        // One anaesthetic record per surgical case.
        builder.HasIndex(x => x.SurgeryCaseId).IsUnique();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class AnaesthesiaEventConfiguration : IEntityTypeConfiguration<AnaesthesiaEvent>
{
    public void Configure(EntityTypeBuilder<AnaesthesiaEvent> builder)
    {
        builder.ToTable("AnaesthesiaEvents", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Description).IsRequired().HasMaxLength(1000);
        builder.Property(x => x.DoseValue).HasPrecision(18, 4);
        builder.Property(x => x.Dose).HasMaxLength(100);
        builder.Property(x => x.Route).HasMaxLength(100);
        builder.Property(x => x.OxygenSaturation).HasPrecision(5, 2);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationDefinition>().WithMany().HasForeignKey(x => x.MedicationDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DoseUnitItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.RouteItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AnaesthesiaRecord>().WithMany().HasForeignKey(x => x.AnaesthesiaRecordId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.AnaesthesiaRecordId, x.OccurredAt });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
