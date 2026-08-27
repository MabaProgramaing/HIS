using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ClinicalAlertConfiguration : IEntityTypeConfiguration<ClinicalAlert>
{
    public void Configure(EntityTypeBuilder<ClinicalAlert> builder)
    {
        builder.ToTable("ClinicalAlerts", "emr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.PatientId).IsRequired();
        builder.Property(a => a.AlertType).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(a => a.Severity).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.Message).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.Recommendation).HasMaxLength(1000);
        builder.Property(a => a.Source).HasMaxLength(100).IsRequired();
        builder.Property(a => a.RuleVersion).IsRequired();
        builder.Property(a => a.RelatedEntityType).HasMaxLength(50);
        builder.Property(a => a.RelatedEntityId);
        builder.Property(a => a.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.ExpiresAt);
        builder.Property(a => a.AcknowledgedBy);
        builder.Property(a => a.AcknowledgedAt);
        builder.Property(a => a.OverriddenBy);
        builder.Property(a => a.OverriddenAt);
        builder.Property(a => a.OverrideReason).HasMaxLength(2000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.AcknowledgedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.OverriddenBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.OverrideReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.PatientId, a.Status });
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
