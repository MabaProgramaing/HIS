using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class DisposalRequestConfiguration : IEntityTypeConfiguration<DisposalRequest>
{
    public void Configure(EntityTypeBuilder<DisposalRequest> builder)
    {
        builder.ToTable("DisposalRequests", "inventory");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Number).HasMaxLength(32).IsRequired();
        builder.Property(d => d.ItemId).IsRequired();
        builder.Property(d => d.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(d => d.UomId).IsRequired();
        builder.Property(d => d.WarehouseId).IsRequired();
        builder.Property(d => d.SourceStockStatus).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(d => d.Reason).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(d => d.Method).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(d => d.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(d => d.Justification).HasMaxLength(1024).IsRequired();
        builder.Property(d => d.EstimatedValue).HasPrecision(18, 4);
        builder.Property(d => d.LotNumber).HasMaxLength(64);
        builder.Property(d => d.RejectionReason).HasMaxLength(512);
        builder.Property(d => d.DestructionCertificateReference).HasMaxLength(128);
        builder.Property(d => d.Notes).HasMaxLength(1024);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(d => d.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(d => d.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(d => d.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(d => d.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockSerial>().WithMany().HasForeignKey(d => d.StockSerialId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => d.Number).IsUnique();
        builder.HasIndex(d => d.Status);
        builder.HasIndex(d => d.Reason);
        builder.HasIndex(d => d.StockLotId);
        builder.HasIndex(d => d.WarehouseId);
    }
}
