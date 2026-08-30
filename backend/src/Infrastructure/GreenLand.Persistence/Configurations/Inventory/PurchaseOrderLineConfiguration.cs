using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> builder)
    {
        builder.ToTable("PurchaseOrderLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.PurchaseOrderId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.OrderedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.ReceivedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.BonusQuantity).HasPrecision(18, 4);
        builder.Property(l => l.UnitCost).HasPrecision(18, 4);
        builder.Property(l => l.RejectedQuantity).HasPrecision(18, 4).IsRequired().HasDefaultValue(0m);
        builder.Property(l => l.ReturnedQuantity).HasPrecision(18, 4).IsRequired().HasDefaultValue(0m);

        // Contract price check (spec §27.3). Nullable throughout: a line priced without an active
        // contract, or raised before contract pricing existed, records nothing rather than a zero.
        builder.Property(l => l.SupplierContractId);
        builder.Property(l => l.ContractPrice).HasPrecision(18, 4);
        builder.Property(l => l.PriceVariancePercent).HasPrecision(9, 4);
        builder.Property(l => l.HasPriceVariance).IsRequired().HasDefaultValue(false);

        builder.Ignore(l => l.RemainingQuantity);
        builder.Ignore(l => l.IsFullyReceived);
        builder.Ignore(l => l.MaxReceivableQuantity);
        builder.Ignore(l => l.OpenQuantity);

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<SupplierContract>().WithMany()
            .HasForeignKey(l => l.SupplierContractId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.PurchaseOrderId);
    }
}
