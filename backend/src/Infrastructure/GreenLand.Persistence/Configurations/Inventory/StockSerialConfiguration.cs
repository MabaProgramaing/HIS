using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class StockSerialConfiguration : IEntityTypeConfiguration<StockSerial>
{
    public void Configure(EntityTypeBuilder<StockSerial> builder)
    {
        builder.ToTable("StockSerials", "inventory");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.ItemId).IsRequired();
        builder.Property(s => s.SerialNumber).HasMaxLength(100).IsRequired();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(s => s.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(s => s.StockLotId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.ItemId, s.SerialNumber }).IsUnique();
    }
}
