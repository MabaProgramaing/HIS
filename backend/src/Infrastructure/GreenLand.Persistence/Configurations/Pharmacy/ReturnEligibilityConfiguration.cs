using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// One facility's return rules (spec §28; HIS-093). One active row per facility; absent rows fall
/// back to the enterprise row and then to the built-in figures.
/// </summary>
public sealed class ReturnEligibilityPolicyConfiguration : IEntityTypeConfiguration<ReturnEligibilityPolicy>
{
    public void Configure(EntityTypeBuilder<ReturnEligibilityPolicy> builder)
    {
        builder.ToTable("ReturnEligibilityPolicies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.MaxMinutesOutOfStorage).IsRequired();
        builder.Property(x => x.ReturnWindowHours).IsRequired();
        builder.Property(x => x.RequirePackagingIntact).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.FacilityId)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"IsActive\" = true");
    }
}
