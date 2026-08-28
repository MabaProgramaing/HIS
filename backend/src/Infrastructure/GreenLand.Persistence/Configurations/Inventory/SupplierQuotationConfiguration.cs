using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class SupplierQuotationConfiguration : IEntityTypeConfiguration<SupplierQuotation>
{
    public void Configure(EntityTypeBuilder<SupplierQuotation> builder)
    {
        builder.ToTable("SupplierQuotations", "inventory");

        builder.HasKey(q => q.Id);

        builder.Property(q => q.Number).HasMaxLength(32).IsRequired();
        builder.Property(q => q.RequestForQuotationId).IsRequired();
        builder.Property(q => q.RfqVersion).IsRequired();
        builder.Property(q => q.SupplierId).IsRequired();
        builder.Property(q => q.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(q => q.Currency).HasMaxLength(3).IsRequired();
        builder.Property(q => q.PaymentTerms).HasMaxLength(500);
        builder.Property(q => q.DeliveryTerms).HasMaxLength(500);
        builder.Property(q => q.TaxPercent).HasPrecision(9, 4);
        builder.Property(q => q.DiscountPercent).HasPrecision(9, 4);
        builder.Property(q => q.SupplierReference).HasMaxLength(120);

        builder.Property(q => q.CreatedAt).IsRequired();
        builder.Property(q => q.RowVersion).IsConcurrencyToken();

        builder.HasMany(q => q.Lines).WithOne().HasForeignKey(l => l.SupplierQuotationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(q => q.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasOne<RequestForQuotation>().WithMany().HasForeignKey(q => q.RequestForQuotationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(q => q.SupplierId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(q => q.Number).IsUnique();
        builder.HasIndex(q => new { q.RequestForQuotationId, q.SupplierId });
    }
}

public sealed class SupplierQuotationLineConfiguration : IEntityTypeConfiguration<SupplierQuotationLine>
{
    public void Configure(EntityTypeBuilder<SupplierQuotationLine> builder)
    {
        builder.ToTable("SupplierQuotationLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.SupplierQuotationId).IsRequired();
        builder.Property(l => l.RfqLineId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.UnitPrice).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.IsAvailable).IsRequired();
        builder.Property(l => l.AwardState).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.AwardRationale).HasMaxLength(1000);
        builder.Property(l => l.Notes).HasMaxLength(1000);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasIndex(l => l.RfqLineId);
    }
}
