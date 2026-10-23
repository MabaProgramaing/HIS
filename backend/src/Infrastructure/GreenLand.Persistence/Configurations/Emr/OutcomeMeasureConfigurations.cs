using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class OutcomeMeasureConfiguration : IEntityTypeConfiguration<OutcomeMeasure>
{
    public void Configure(EntityTypeBuilder<OutcomeMeasure> builder)
    {
        builder.ToTable("OutcomeMeasures", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InstrumentCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Timepoint).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Total).HasPrecision(9, 2);
        builder.Property(x => x.BandCode).HasMaxLength(32);
        builder.Property(x => x.ContextCode).HasMaxLength(32);
        builder.Property(x => x.Notes).HasMaxLength(OutcomeMeasure.MaxNotesLength);
        builder.Property(x => x.EnteredInErrorReason).HasMaxLength(OutcomeMeasure.MaxReasonLength);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Admission>().WithMany().HasForeignKey(x => x.AdmissionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FollowUp>().WithMany().HasForeignKey(x => x.FollowUpId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AssessedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.EnteredInErrorReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Responses).WithOne().HasForeignKey(r => r.OutcomeMeasureId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Responses).HasField("_responses").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => new { x.PatientId, x.AssessedAt });
        builder.HasIndex(x => new { x.AdmissionId, x.InstrumentCode, x.Timepoint });
    }
}

public sealed class OutcomeMeasureResponseConfiguration : IEntityTypeConfiguration<OutcomeMeasureResponse>
{
    public void Configure(EntityTypeBuilder<OutcomeMeasureResponse> builder)
    {
        builder.ToTable("OutcomeMeasureResponses", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ItemCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Value).HasPrecision(9, 2);
        builder.Property(x => x.Mode).HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OutcomeMeasureId, x.ItemCode }).IsUnique();
    }
}

public sealed class OutcomeInstrumentSettingConfiguration : IEntityTypeConfiguration<OutcomeInstrumentSetting>
{
    public void Configure(EntityTypeBuilder<OutcomeInstrumentSetting> builder)
    {
        builder.ToTable("OutcomeInstrumentSettings", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InstrumentCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasIndex(x => x.InstrumentCode).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}
