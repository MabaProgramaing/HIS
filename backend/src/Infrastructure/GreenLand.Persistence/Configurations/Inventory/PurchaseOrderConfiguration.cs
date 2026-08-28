using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        builder.ToTable("PurchaseOrders", "inventory");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Number).HasMaxLength(32).IsRequired();
        builder.Property(p => p.SupplierId).IsRequired();
        builder.Property(p => p.WarehouseId).IsRequired();
        builder.Property(p => p.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(p => p.SourceRequisitionId);
        builder.Property(p => p.SourceQuotationId);
        builder.Property(p => p.Currency).HasMaxLength(3);
        builder.Property(p => p.PaymentTerms).HasMaxLength(500);
        builder.Property(p => p.DeliveryTerms).HasMaxLength(500);
        builder.Property(p => p.TaxPercent).HasPrecision(9, 4);
        builder.Property(p => p.DiscountPercent).HasPrecision(9, 4);
        builder.Property(p => p.ClosureExplanation).HasMaxLength(2000);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Supplier>().WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(p => p.WarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(p => p.Lines)
            .WithOne()
            .HasForeignKey(l => l.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(p => p.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(p => p.DeliverySchedules)
            .WithOne()
            .HasForeignKey(s => s.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(p => p.DeliverySchedules)
            .HasField("_deliverySchedules")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(p => p.Amendments)
            .WithOne()
            .HasForeignKey(a => a.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(p => p.Amendments)
            .HasField("_amendments")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(p => p.Number).IsUnique();
    }
}

public sealed class PurchaseOrderDeliveryScheduleConfiguration : IEntityTypeConfiguration<PurchaseOrderDeliverySchedule>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderDeliverySchedule> builder)
    {
        builder.ToTable("PurchaseOrderDeliverySchedules", "inventory");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.PurchaseOrderId).IsRequired();
        builder.Property(s => s.PurchaseOrderLineId).IsRequired();
        builder.Property(s => s.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.RequestedDate).IsRequired();
        builder.Property(s => s.Note).HasMaxLength(500);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasIndex(s => s.PurchaseOrderLineId);
    }
}

public sealed class PurchaseOrderAmendmentConfiguration : IEntityTypeConfiguration<PurchaseOrderAmendment>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderAmendment> builder)
    {
        builder.ToTable("PurchaseOrderAmendments", "inventory");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.PurchaseOrderId).IsRequired();
        builder.Property(a => a.AmendmentNumber).IsRequired();
        builder.Property(a => a.ChangeSummary).HasMaxLength(2000).IsRequired();
        builder.Property(a => a.Reason).HasMaxLength(2000);
        builder.Property(a => a.AmendedAt).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasIndex(a => new { a.PurchaseOrderId, a.AmendmentNumber }).IsUnique();
    }
}

public sealed class SupplierConfirmationConfiguration : IEntityTypeConfiguration<SupplierConfirmation>
{
    public void Configure(EntityTypeBuilder<SupplierConfirmation> builder)
    {
        builder.ToTable("SupplierConfirmations", "inventory");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.PurchaseOrderId).IsRequired();
        builder.Property(c => c.ConfirmationDate).IsRequired();
        builder.Property(c => c.SupplierReference).HasMaxLength(120);
        builder.Property(c => c.Note).HasMaxLength(2000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasMany(c => c.Lines).WithOne().HasForeignKey(l => l.SupplierConfirmationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasOne<PurchaseOrder>().WithMany().HasForeignKey(c => c.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => c.PurchaseOrderId);
    }
}

public sealed class SupplierConfirmationLineConfiguration : IEntityTypeConfiguration<SupplierConfirmationLine>
{
    public void Configure(EntityTypeBuilder<SupplierConfirmationLine> builder)
    {
        builder.ToTable("SupplierConfirmationLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.SupplierConfirmationId).IsRequired();
        builder.Property(l => l.PurchaseOrderLineId).IsRequired();
        builder.Property(l => l.Outcome).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(l => l.ConfirmedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.SubstituteDescription).HasMaxLength(500);
        builder.Property(l => l.Note).HasMaxLength(1000);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasIndex(l => l.PurchaseOrderLineId);
    }
}
