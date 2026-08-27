using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CostCenterConfiguration : IEntityTypeConfiguration<CostCenter>
{
    public void Configure(EntityTypeBuilder<CostCenter> builder)
    {
        // Named BillingCostCenters, not CostCenters, because the SQLite provider (used by the
        // Application-layer test fixture) has no concept of PG schemas -- "billing"."CostCenters"
        // and "hr"."CostCenters" would otherwise collide into the same SQLite table name.
        builder.ToTable("BillingCostCenters", "billing");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.IsActive).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasIndex(c => c.Code).IsUnique();

        builder.HasOne<CostCenter>()
            .WithMany()
            .HasForeignKey(c => c.ParentCostCenterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
