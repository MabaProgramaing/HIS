using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class SupplierContractConfiguration : IEntityTypeConfiguration<SupplierContract>
{
    public void Configure(EntityTypeBuilder<SupplierContract> builder)
    {
        builder.ToTable("SupplierContracts", "inventory");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ContractNumber).HasMaxLength(64).IsRequired();
        builder.Property(c => c.SupplierId).IsRequired();
        builder.Property(c => c.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(c => c.EffectiveFrom).IsRequired();
        builder.Property(c => c.EffectiveTo);
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.PaymentTerms).HasMaxLength(512);
        builder.Property(c => c.DeliveryTerms).HasMaxLength(512);
        builder.Property(c => c.Notes).HasMaxLength(2048);
        builder.Property(c => c.TerminationReason).HasMaxLength(1024);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Supplier>().WithMany().HasForeignKey(c => c.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(c => c.FacilityWarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.ContractNumber).IsUnique();
        builder.HasIndex(c => new { c.SupplierId, c.Status });

        builder.HasMany(c => c.Lines)
            .WithOne()
            .HasForeignKey(l => l.SupplierContractId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Metadata.FindNavigation(nameof(SupplierContract.Lines))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class SupplierContractLineConfiguration : IEntityTypeConfiguration<SupplierContractLine>
{
    public void Configure(EntityTypeBuilder<SupplierContractLine> builder)
    {
        builder.ToTable("SupplierContractLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.SupplierContractId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.ContractPrice).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.EffectiveFrom).IsRequired();
        builder.Property(l => l.EffectiveTo);
        builder.Property(l => l.MinimumOrderQuantity).HasPrecision(18, 4);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.SubstituteItemId).OnDelete(DeleteBehavior.Restrict);

        // Looked up by (item, date) on every priced purchase order line.
        builder.HasIndex(l => new { l.SupplierContractId, l.ItemId, l.EffectiveFrom });

        builder.HasMany(l => l.VolumeBreaks)
            .WithOne()
            .HasForeignKey(b => b.SupplierContractLineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Metadata.FindNavigation(nameof(SupplierContractLine.VolumeBreaks))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class SupplierContractVolumeBreakConfiguration : IEntityTypeConfiguration<SupplierContractVolumeBreak>
{
    public void Configure(EntityTypeBuilder<SupplierContractVolumeBreak> builder)
    {
        builder.ToTable("SupplierContractVolumeBreaks", "inventory");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.SupplierContractLineId).IsRequired();
        builder.Property(b => b.MinimumQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(b => b.Price).HasPrecision(18, 4).IsRequired();

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasIndex(b => new { b.SupplierContractLineId, b.MinimumQuantity }).IsUnique();
    }
}
