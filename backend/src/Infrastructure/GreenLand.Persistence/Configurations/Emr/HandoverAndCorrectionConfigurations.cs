using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

// Nursing shift handover (spec §37) and the record-correction request trail (spec §87).

public sealed class NursingHandoverConfiguration : IEntityTypeConfiguration<NursingHandover>
{
    public void Configure(EntityTypeBuilder<NursingHandover> builder)
    {
        builder.ToTable("NursingHandovers", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Situation).IsRequired().HasMaxLength(4000);
        builder.Property(x => x.Background).HasMaxLength(4000);
        builder.Property(x => x.Assessment).HasMaxLength(4000);
        builder.Property(x => x.Recommendation).HasMaxLength(4000);
        builder.Property(x => x.WatchItems).HasMaxLength(2000);
        builder.Property(x => x.Shift).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Admission>().WithMany().HasForeignKey(x => x.AdmissionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PatientId, x.ShiftDate, x.Shift });
        builder.HasIndex(x => new { x.WardId, x.ShiftDate, x.Shift });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class RecordCorrectionRequestConfiguration : IEntityTypeConfiguration<RecordCorrectionRequest>
{
    public void Configure(EntityTypeBuilder<RecordCorrectionRequest> builder)
    {
        builder.ToTable("RecordCorrectionRequests", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TargetEntityType).IsRequired().HasMaxLength(100);
        builder.Property(x => x.TargetDescription).IsRequired().HasMaxLength(500);
        builder.Property(x => x.WhatIsWrong).IsRequired().HasMaxLength(2000);
        builder.Property(x => x.ProposedCorrection).IsRequired().HasMaxLength(2000);
        builder.Property(x => x.Reason).HasMaxLength(200);
        builder.Property(x => x.ReviewDecisionNotes).HasMaxLength(2000);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PatientId, x.Status });
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.TargetEntityType, x.TargetEntityId });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PatientMergeRequestConfiguration : IEntityTypeConfiguration<PatientMergeRequest>
{
    public void Configure(EntityTypeBuilder<PatientMergeRequest> builder)
    {
        builder.ToTable("PatientMergeRequests", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).IsRequired().HasMaxLength(1000);
        builder.Property(x => x.ReviewNotes).HasMaxLength(2000);
        builder.Property(x => x.ExecutionSummary).HasMaxLength(4000);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.SourcePatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.TargetPatientId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PacsConfigurationConfiguration : IEntityTypeConfiguration<PacsConfiguration>
{
    public void Configure(EntityTypeBuilder<PacsConfiguration> builder)
    {
        builder.ToTable("PacsConfigurations", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.UrlTemplate).IsRequired().HasMaxLength(1000);
        builder.Property(x => x.DisplayName).HasMaxLength(100);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
