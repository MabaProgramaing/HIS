using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ReturnTransactionConfiguration : IEntityTypeConfiguration<ReturnTransaction>
{
    public void Configure(EntityTypeBuilder<ReturnTransaction> builder)
    {
        builder.ToTable("ReturnTransactions", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Number).HasMaxLength(32).IsRequired();
        builder.Property(r => r.ReturnType).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.ItemId).IsRequired();
        builder.Property(r => r.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(r => r.UomId).IsRequired();
        builder.Property(r => r.WarehouseId).IsRequired();
        builder.Property(r => r.Condition).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Disposition).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Reason).HasMaxLength(512).IsRequired();
        builder.Property(r => r.LotNumber).HasMaxLength(64);
        builder.Property(r => r.SourceDocumentReference).HasMaxLength(64);
        builder.Property(r => r.EvidenceNote).HasMaxLength(1024);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(r => r.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(r => r.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockSerial>().WithMany().HasForeignKey(r => r.StockSerialId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(r => r.SourceLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(r => r.DestinationLocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.Number).IsUnique();
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.ReturnType);
        builder.HasIndex(r => r.StockLotId);
        builder.HasIndex(r => r.SourceDocumentId);
    }
}
