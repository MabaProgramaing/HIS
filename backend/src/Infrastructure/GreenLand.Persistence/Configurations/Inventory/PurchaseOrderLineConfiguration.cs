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

        builder.Ignore(l => l.RemainingQuantity);
        builder.Ignore(l => l.IsFullyReceived);
        builder.Ignore(l => l.MaxReceivableQuantity);
        builder.Ignore(l => l.OpenQuantity);

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.PurchaseOrderId);
    }
}
