using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Break-glass access to a medication profile (spec §47; HIS-099).</summary>
public sealed class PharmacyBreakGlassAccessConfiguration : IEntityTypeConfiguration<PharmacyBreakGlassAccess>
{
    public void Configure(EntityTypeBuilder<PharmacyBreakGlassAccess> builder)
    {
        builder.ToTable("PharmacyBreakGlassAccesses", "pharmacy");

        builder.Property(a => a.Reason).IsRequired().HasMaxLength(2000);
        builder.Property(a => a.ReviewNote).HasMaxLength(2000);
        builder.Property(a => a.ReviewOutcome).HasConversion<string>().HasMaxLength(30);
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.Ignore(a => a.NeedsReview);

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(a => a.AppUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(a => a.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany()
            .HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(a => a.ReasonItemId).OnDelete(DeleteBehavior.Restrict);

        // The gate asks "is this user's glass open on this patient right now", on every profile read.
        builder.HasIndex(a => new { a.AppUserId, a.PatientId, a.ExpiresAt });

        // The review list reads the unreviewed ones.
        builder.HasIndex(a => a.ReviewedAt);
    }
}
