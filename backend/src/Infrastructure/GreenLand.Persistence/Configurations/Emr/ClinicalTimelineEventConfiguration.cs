using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ClinicalTimelineEventConfiguration : IEntityTypeConfiguration<ClinicalTimelineEvent>
{
    public void Configure(EntityTypeBuilder<ClinicalTimelineEvent> builder)
    {
        builder.ToTable("ClinicalTimelineEvents", "emr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.PatientId).IsRequired();
        builder.Property(e => e.EncounterId);
        builder.Property(e => e.EventType).HasMaxLength(100).IsRequired();
        builder.Property(e => e.EventTime).IsRequired();
        builder.Property(e => e.Summary).HasMaxLength(500).IsRequired();
        builder.Property(e => e.SummaryKey).HasMaxLength(100);
        builder.Property(e => e.SummaryParams).HasMaxLength(2000);
        builder.Property(e => e.SourceEntityType).HasMaxLength(100).IsRequired();
        builder.Property(e => e.SourceEntityId).IsRequired();
        builder.Property(e => e.Facility).HasMaxLength(200);
        builder.Property(e => e.Department).HasMaxLength(200);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(e => e.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Encounter>()
            .WithMany()
            .HasForeignKey(e => e.EncounterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.PatientId, e.EventTime });
        builder.HasIndex(e => new { e.PatientId, e.EventType });
        builder.HasIndex(e => e.EncounterId);
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
