using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class StockLotConfiguration : IEntityTypeConfiguration<StockLot>
{
    public void Configure(EntityTypeBuilder<StockLot> builder)
    {
        builder.ToTable("StockLots", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.LotNumber).HasMaxLength(100).IsRequired();
        builder.Property(l => l.CountryOfOrigin).HasMaxLength(100);
        builder.Property(l => l.IsRecallBlocked).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Manufacturer>().WithMany().HasForeignKey(l => l.ManufacturerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.ItemId, l.LotNumber }).IsUnique();
        builder.HasIndex(l => l.ExpiryDate);
        builder.HasIndex(l => l.ConsignmentAgreementId);
    }
}
