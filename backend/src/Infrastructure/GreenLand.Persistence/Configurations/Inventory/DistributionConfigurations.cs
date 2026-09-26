using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class DepartmentRequisitionConfiguration : IEntityTypeConfiguration<DepartmentRequisition>
{
    public void Configure(EntityTypeBuilder<DepartmentRequisition> builder)
    {
        builder.ToTable("DepartmentRequisitions", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Number).HasMaxLength(32).IsRequired();
        builder.Property(r => r.RequestingWarehouseId).IsRequired();
        builder.Property(r => r.SupplyingWarehouseId).IsRequired();
        builder.Property(r => r.Priority).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.CostCenterReference).HasMaxLength(64);
        builder.Property(r => r.Notes).HasMaxLength(1024);
        builder.Property(r => r.ClosureExplanation).HasMaxLength(1024);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(r => r.RequestingWarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(r => r.SupplyingWarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(r => r.DestinationLocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Lines)
            .WithOne()
            .HasForeignKey(l => l.DepartmentRequisitionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(r => r.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(r => r.Number).IsUnique();
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.SupplyingWarehouseId);
        builder.HasIndex(r => r.RequestingWarehouseId);
    }
}

public sealed class DepartmentRequisitionLineConfiguration : IEntityTypeConfiguration<DepartmentRequisitionLine>
{
    public void Configure(EntityTypeBuilder<DepartmentRequisitionLine> builder)
    {
        builder.ToTable("DepartmentRequisitionLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.DepartmentRequisitionId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.RequestedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.IssuedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.UnfulfilledQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.UnfulfilledReason).HasMaxLength(512);
        builder.Property(l => l.SubstitutionAcceptability).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(l => l.Priority).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(l => l.Note).HasMaxLength(512);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.DepartmentRequisitionId);
    }
}

public sealed class PickListConfiguration : IEntityTypeConfiguration<PickList>
{
    public void Configure(EntityTypeBuilder<PickList> builder)
    {
        builder.ToTable("PickLists", "inventory");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Number).HasMaxLength(32).IsRequired();
        builder.Property(p => p.DepartmentRequisitionId).IsRequired();
        builder.Property(p => p.SupplyingWarehouseId).IsRequired();
        builder.Property(p => p.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.Notes).HasMaxLength(1024);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<DepartmentRequisition>().WithMany().HasForeignKey(p => p.DepartmentRequisitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(p => p.SupplyingWarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(p => p.Lines)
            .WithOne()
            .HasForeignKey(l => l.PickListId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(p => p.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(p => p.Number).IsUnique();
        builder.HasIndex(p => p.Status);
        builder.HasIndex(p => p.DepartmentRequisitionId);
    }
}

public sealed class PickLineConfiguration : IEntityTypeConfiguration<PickLine>
{
    public void Configure(EntityTypeBuilder<PickLine> builder)
    {
        builder.ToTable("PickLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.PickListId).IsRequired();
        builder.Property(l => l.DepartmentRequisitionLineId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.RequestedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.PickedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.SuggestedLotNumber).HasMaxLength(64);
        builder.Property(l => l.PickedLotNumber).HasMaxLength(64);
        builder.Property(l => l.OverrideReason).HasMaxLength(512);
        builder.Property(l => l.UnavailableReason).HasMaxLength(512);
        builder.Property(l => l.Status).IsRequired().HasConversion<string>().HasMaxLength(24);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DepartmentRequisitionLine>().WithMany().HasForeignKey(l => l.DepartmentRequisitionLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(l => l.SuggestedStockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(l => l.PickedStockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(l => l.SuggestedLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(l => l.PickedLocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.PickListId);
    }
}

public sealed class StockTransferConfiguration : IEntityTypeConfiguration<StockTransfer>
{
    public void Configure(EntityTypeBuilder<StockTransfer> builder)
    {
        builder.ToTable("StockTransfers", "inventory");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Number).HasMaxLength(32).IsRequired();
        builder.Property(t => t.SourceWarehouseId).IsRequired();
        builder.Property(t => t.DestinationWarehouseId).IsRequired();
        builder.Property(t => t.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(t => t.ReferenceNumber).HasMaxLength(64);
        builder.Property(t => t.Notes).HasMaxLength(1024);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(t => t.SourceWarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(t => t.DestinationWarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DepartmentRequisition>().WithMany().HasForeignKey(t => t.DepartmentRequisitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(t => t.Lines)
            .WithOne()
            .HasForeignKey(l => l.StockTransferId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(t => t.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(t => t.Number).IsUnique();
        builder.HasIndex(t => t.Status);
        builder.HasIndex(t => t.SourceWarehouseId);
        builder.HasIndex(t => t.DestinationWarehouseId);
    }
}

public sealed class StockTransferLineConfiguration : IEntityTypeConfiguration<StockTransferLine>
{
    public void Configure(EntityTypeBuilder<StockTransferLine> builder)
    {
        builder.ToTable("StockTransferLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.StockTransferId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.DispatchedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.ReceivedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.LotNumber).HasMaxLength(64);
        builder.Property(l => l.DiscrepancyResolution).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(l => l.DiscrepancyNote).HasMaxLength(1024);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(l => l.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(l => l.SourceLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(l => l.DestinationLocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.StockTransferId);
    }
}
