using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// The first dose of a new order, from verification to administration (spec §12; HIS-120). One row
/// per pharmacy order: the unique index is what makes opening it twice a no-op, which matters
/// because a re-verified order runs the same code again.
/// </summary>
public sealed class FirstDoseTrackingConfiguration : IEntityTypeConfiguration<FirstDoseTracking>
{
    public void Configure(EntityTypeBuilder<FirstDoseTracking> builder)
    {
        builder.ToTable("FirstDoseTrackings", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Stage).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.VerifiedAt).IsRequired();
        builder.Property(x => x.LastEvaluatedAt).IsRequired();
        builder.Property(x => x.ClosureReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.IsOpen);

        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationOrder>().WithMany().HasForeignKey(x => x.MedicationOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationAdministration>().WithMany().HasForeignKey(x => x.MedicationAdministrationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PharmacyOrderId).IsUnique().HasFilter("\"IsDeleted\" = false");

        // The sweep's own query: open rows, oldest first. Without this it is a table scan every
        // five minutes, for ever.
        builder.HasIndex(x => new { x.ResolvedAt, x.VerifiedAt });
        builder.HasIndex(x => x.Stage);
    }
}
