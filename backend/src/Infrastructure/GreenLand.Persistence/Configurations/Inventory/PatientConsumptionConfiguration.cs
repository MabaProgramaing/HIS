using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class PatientConsumptionConfiguration : IEntityTypeConfiguration<PatientConsumption>
{
    public void Configure(EntityTypeBuilder<PatientConsumption> builder)
    {
        builder.ToTable("PatientConsumptions", "inventory");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ItemId).IsRequired();
        builder.Property(c => c.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.UomId).IsRequired();
        builder.Property(c => c.SourceWarehouseId).IsRequired();
        builder.Property(c => c.ConsumedAt).IsRequired();
        builder.Property(c => c.Source).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(c => c.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.LotNumber).HasMaxLength(64);
        builder.Property(c => c.CostCenterReference).HasMaxLength(64);
        builder.Property(c => c.ReversalReason).HasMaxLength(512);
        builder.Property(c => c.CorrelationId).HasMaxLength(128);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(c => c.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(c => c.SourceWarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(c => c.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockSerial>().WithMany().HasForeignKey(c => c.StockSerialId).OnDelete(DeleteBehavior.Restrict);

        // Recall tracing walks lot to patient, and the consumption report walks patient to item;
        // both are the hot paths this covers.
        builder.HasIndex(c => c.StockLotId);
        builder.HasIndex(c => c.PatientId);
        builder.HasIndex(c => c.ProcedureId);
        builder.HasIndex(c => c.ItemId);
        builder.HasIndex(c => c.Status);
    }
}
