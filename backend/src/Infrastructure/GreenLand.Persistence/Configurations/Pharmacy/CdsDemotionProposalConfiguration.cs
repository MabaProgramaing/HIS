using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// A proposal to make a CDS rule quieter, with the evidence that produced it (spec §17; HIS-123).
/// The evidence columns are stored rather than recomputed: counts move with every verification, and
/// a proposal that recalculated itself would change its own justification while somebody read it.
/// </summary>
public sealed class CdsDemotionProposalConfiguration : IEntityTypeConfiguration<CdsDemotionProposal>
{
    public void Configure(EntityTypeBuilder<CdsDemotionProposal> builder)
    {
        builder.ToTable("CdsDemotionProposals", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ObservedSeverity).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.ProposedSeverity).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.OverrideRate).HasPrecision(5, 1).IsRequired();
        builder.Property(x => x.TopReasonShare).HasPrecision(5, 1);
        builder.Property(x => x.DecisionNotes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.IsOpen);

        builder.HasOne<CdsRule>().WithMany().HasForeignKey(x => x.CdsRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CdsRule>().WithMany().HasForeignKey(x => x.ResultingCdsRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ProposedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.TopReasonItemId).OnDelete(DeleteBehavior.Restrict);

        // One open proposal per rule kind: two committees arguing about the same rule from different
        // evidence windows is how a safety change gets made twice.
        builder.HasIndex(x => x.Kind)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"Status\" = 'Proposed'");

        builder.HasIndex(x => x.Status);
    }
}
