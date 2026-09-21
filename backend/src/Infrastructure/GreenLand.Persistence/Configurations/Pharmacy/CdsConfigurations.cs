using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// The governed presentation of decision support, and the record of which rules judged which
/// signature (spec §17; HIS-087).
/// </summary>
public sealed class CdsRuleConfiguration : IEntityTypeConfiguration<CdsRule>
{
    public void Configure(EntityTypeBuilder<CdsRule> builder)
    {
        builder.ToTable("CdsRules", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.IsInterruptive).IsRequired();
        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.Source).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        // One version per kind per scope; the older versions stay so past decisions stay explicable.
        builder.HasIndex(x => new { x.FacilityId, x.Kind, x.Version }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.Kind, x.IsActive });
    }
}

public sealed class VerificationRuleEvaluationConfiguration : IEntityTypeConfiguration<VerificationRuleEvaluation>
{
    public void Configure(EntityTypeBuilder<VerificationRuleEvaluation> builder)
    {
        builder.ToTable("VerificationRuleEvaluations", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.RuleSource).HasMaxLength(100).IsRequired();
        builder.Property(x => x.RuleVersion).HasMaxLength(50);
        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.WasInterruptive).IsRequired();
        builder.Property(x => x.WasOverridden).IsRequired();

        builder.HasOne<CdsRule>().WithMany().HasForeignKey(x => x.CdsRuleId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PharmacyVerificationId);
        builder.HasIndex(x => new { x.Kind, x.WasOverridden });
    }
}
