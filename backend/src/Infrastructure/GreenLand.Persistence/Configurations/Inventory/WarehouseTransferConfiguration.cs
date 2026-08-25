using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class WarehouseTransferConfiguration : IEntityTypeConfiguration<WarehouseTransfer>
{
    public void Configure(EntityTypeBuilder<WarehouseTransfer> builder)
    {
        builder.ToTable("WarehouseTransfers", "inventory");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Number).HasMaxLength(32).IsRequired();
        builder.Property(t => t.SourceWarehouseId).IsRequired();
        builder.Property(t => t.DestinationWarehouseId).IsRequired();
        builder.Property(t => t.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(t => t.ReferenceNumber).HasMaxLength(64);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(t => t.SourceWarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(t => t.DestinationWarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(t => t.Lines)
            .WithOne()
            .HasForeignKey(l => l.WarehouseTransferId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(t => t.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(t => t.Number).IsUnique();
    }
}
