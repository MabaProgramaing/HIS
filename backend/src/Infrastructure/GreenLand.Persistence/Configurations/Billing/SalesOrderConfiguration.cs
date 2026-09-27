using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class SalesOrderConfiguration : IEntityTypeConfiguration<SalesOrder>
{
    public void Configure(EntityTypeBuilder<SalesOrder> builder)
    {
        builder.ToTable("SalesOrders", "billing");

        PricedSalesMapping.ConfigureDocument(builder);

        builder.Property(o => o.Number).HasMaxLength(64).IsRequired();
        builder.Property(o => o.OrderDate).IsRequired();
        builder.Property(o => o.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(o => o.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Quotation>().WithMany().HasForeignKey(o => o.SourceQuotationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(o => o.Lines)
            .WithOne()
            .HasForeignKey(l => l.SalesOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(o => o.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(o => o.Number).IsUnique();
        builder.HasIndex(o => o.Status);
        builder.HasIndex(o => o.SourceQuotationId);
    }
}

public sealed class SalesOrderLineConfiguration : IEntityTypeConfiguration<SalesOrderLine>
{
    public void Configure(EntityTypeBuilder<SalesOrderLine> builder)
    {
        builder.ToTable("SalesOrderLines", "billing");

        PricedSalesMapping.ConfigureLine(builder);

        builder.Property(l => l.SalesOrderId).IsRequired();
        builder.Property(l => l.ReservedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.DeliveredQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.InvoicedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Ignore(l => l.RequiresDelivery);
        builder.Ignore(l => l.OpenToReserve);
        builder.Ignore(l => l.OpenToDeliver);
        builder.Ignore(l => l.InvoiceableQuantity);
        builder.Ignore(l => l.IsFullyInvoiced);

        builder.HasOne<Account>().WithMany().HasForeignKey(l => l.RevenueAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.SalesOrderId, l.LineNumber }).IsUnique();
    }
}

public sealed class DeliveryNoteConfiguration : IEntityTypeConfiguration<DeliveryNote>
{
    public void Configure(EntityTypeBuilder<DeliveryNote> builder)
    {
        builder.ToTable("DeliveryNotes", "billing");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Number).HasMaxLength(64).IsRequired();
        builder.Property(n => n.DeliveryDate).IsRequired();
        builder.Property(n => n.Notes).HasMaxLength(1000);
        builder.Property(n => n.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.Property(n => n.CreatedAt).IsRequired();
        builder.Property(n => n.RowVersion).IsConcurrencyToken();

        builder.HasOne<SalesOrder>().WithMany().HasForeignKey(n => n.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(n => n.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(n => n.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesInvoice>().WithMany().HasForeignKey(n => n.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(n => n.Lines)
            .WithOne()
            .HasForeignKey(l => l.DeliveryNoteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(n => n.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(n => n.Number).IsUnique();
        builder.HasIndex(n => n.SalesOrderId);
        builder.HasIndex(n => n.SalesInvoiceId);
    }
}

public sealed class DeliveryNoteLineConfiguration : IEntityTypeConfiguration<DeliveryNoteLine>
{
    public void Configure(EntityTypeBuilder<DeliveryNoteLine> builder)
    {
        builder.ToTable("DeliveryNoteLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.OrderedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.ReturnedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Ignore(l => l.ReturnableQuantity);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<SalesOrderLine>().WithMany().HasForeignKey(l => l.SalesOrderLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.DeliveryNoteId, l.LineNumber }).IsUnique();
        builder.HasIndex(l => l.SalesOrderLineId);
        builder.HasIndex(l => l.ItemId);
    }
}
