using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class SalesControlPolicyConfiguration : IEntityTypeConfiguration<SalesControlPolicy>
{
    public void Configure(EntityTypeBuilder<SalesControlPolicy> builder)
    {
        builder.ToTable("SalesControlPolicies", "billing");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.MinimumMarginPercent).HasPrecision(9, 4);
        builder.Property(p => p.MaximumDiscountPercent).HasPrecision(9, 4);
        builder.Property(p => p.ManualDiscountApprovalPercent).HasPrecision(9, 4);
        builder.Property(p => p.Action).HasConversion<string>().HasMaxLength(24).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();
    }
}

public sealed class ItemSalesControlConfiguration : IEntityTypeConfiguration<ItemSalesControl>
{
    public void Configure(EntityTypeBuilder<ItemSalesControl> builder)
    {
        builder.ToTable("ItemSalesControls", "billing");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.MinimumPrice).HasPrecision(18, 4);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(c => c.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.ItemId).IsUnique();
    }
}

public sealed class SalesControlApprovalConfiguration : IEntityTypeConfiguration<SalesControlApproval>
{
    public void Configure(EntityTypeBuilder<SalesControlApproval> builder)
    {
        builder.ToTable("SalesControlApprovals", "billing");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.DocumentType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(a => a.DocumentNumber).HasMaxLength(64).IsRequired();
        builder.Property(a => a.DocumentAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(a => a.Breaches).HasMaxLength(4000).IsRequired();
        builder.Property(a => a.BreachSignature).HasMaxLength(64).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(a => a.RequestedAt).IsRequired();
        builder.Property(a => a.DecisionReason).HasMaxLength(1000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Customer>().WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.DocumentType, a.DocumentId });
        builder.HasIndex(a => a.Status);
    }
}
