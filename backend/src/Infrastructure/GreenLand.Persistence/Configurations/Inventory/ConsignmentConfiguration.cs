using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ConsignmentAgreementConfiguration : IEntityTypeConfiguration<ConsignmentAgreement>
{
    public void Configure(EntityTypeBuilder<ConsignmentAgreement> builder)
    {
        builder.ToTable("ConsignmentAgreements", "inventory");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Number).HasMaxLength(32).IsRequired();
        builder.Property(a => a.SupplierId).IsRequired();
        builder.Property(a => a.WarehouseId).IsRequired();
        builder.Property(a => a.Model).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(a => a.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.ExternalReference).HasMaxLength(128);
        builder.Property(a => a.Notes).HasMaxLength(1024);
        builder.Property(a => a.TerminationReason).HasMaxLength(512);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Supplier>().WithMany().HasForeignKey(a => a.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(a => a.WarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(a => a.Lines)
            .WithOne()
            .HasForeignKey(l => l.ConsignmentAgreementId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(a => a.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(a => a.Number).IsUnique();
        builder.HasIndex(a => a.Status);
        builder.HasIndex(a => new { a.SupplierId, a.WarehouseId });
    }
}

public sealed class ConsignmentAgreementLineConfiguration : IEntityTypeConfiguration<ConsignmentAgreementLine>
{
    public void Configure(EntityTypeBuilder<ConsignmentAgreementLine> builder)
    {
        builder.ToTable("ConsignmentAgreementLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.ConsignmentAgreementId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.UnitPrice).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(l => l.TargetQuantity).HasPrecision(18, 4);
        builder.Property(l => l.ReorderPoint).HasPrecision(18, 4);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.ConsignmentAgreementId, l.ItemId }).IsUnique();
    }
}

public sealed class ConsignmentConsumptionConfiguration : IEntityTypeConfiguration<ConsignmentConsumption>
{
    public void Configure(EntityTypeBuilder<ConsignmentConsumption> builder)
    {
        builder.ToTable("ConsignmentConsumptions", "inventory");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ConsignmentAgreementId).IsRequired();
        builder.Property(c => c.ItemId).IsRequired();
        builder.Property(c => c.WarehouseId).IsRequired();
        builder.Property(c => c.LotNumber).HasMaxLength(64);
        builder.Property(c => c.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.UnitPrice).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(c => c.Status).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(c => c.SupplierInvoiceReference).HasMaxLength(64);
        builder.Property(c => c.DisputeReason).HasMaxLength(512);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<ConsignmentAgreement>().WithMany().HasForeignKey(c => c.ConsignmentAgreementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(c => c.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(c => c.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(c => c.StockLotId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.ConsignmentAgreementId);
        builder.HasIndex(c => c.StockLotId);
    }
}
