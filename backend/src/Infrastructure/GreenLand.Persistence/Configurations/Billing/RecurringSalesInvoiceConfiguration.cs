using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class RecurringSalesInvoiceConfiguration : IEntityTypeConfiguration<RecurringSalesInvoice>
{
    public void Configure(EntityTypeBuilder<RecurringSalesInvoice> builder)
    {
        builder.ToTable("RecurringSalesInvoices", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Code).HasMaxLength(32).IsRequired();
        builder.Property(r => r.Name).HasMaxLength(200).IsRequired();
        builder.Property(r => r.Description).HasMaxLength(1000);
        builder.Property(r => r.CurrencyCode).HasMaxLength(3);
        builder.Property(r => r.Frequency).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(16).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Customer>().WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.RecurringSalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(r => r.Code).IsUnique();
        builder.HasIndex(r => new { r.Status, r.NextRunDate });
        builder.HasIndex(r => r.CustomerId);
        builder.HasIndex(r => r.CompanyId);
    }
}

public sealed class RecurringSalesInvoiceLineConfiguration : IEntityTypeConfiguration<RecurringSalesInvoiceLine>
{
    public void Configure(EntityTypeBuilder<RecurringSalesInvoiceLine> builder)
    {
        builder.ToTable("RecurringSalesInvoiceLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.UnitPrice).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.DiscountValue).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.DiscountType).HasConversion<string>().HasMaxLength(16);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(l => l.RevenueAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaxCode>().WithMany().HasForeignKey(l => l.TaxCodeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaxGroup>().WithMany().HasForeignKey(l => l.TaxGroupId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.RecurringSalesInvoiceId, l.LineNumber }).IsUnique();
        builder.HasIndex(l => l.ItemId);
        builder.HasIndex(l => l.RevenueAccountId);
        builder.HasIndex(l => l.TaxCodeId);
        builder.HasIndex(l => l.TaxGroupId);
    }
}

public sealed class RecurringSalesInvoiceRunConfiguration : IEntityTypeConfiguration<RecurringSalesInvoiceRun>
{
    public void Configure(EntityTypeBuilder<RecurringSalesInvoiceRun> builder)
    {
        builder.ToTable("RecurringSalesInvoiceRuns", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.GeneratedAt).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<RecurringSalesInvoice>().WithMany().HasForeignKey(r => r.RecurringSalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesInvoice>().WithMany().HasForeignKey(r => r.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);

        // The idempotency key (spec §164): one invoice per schedule per occurrence.
        builder.HasIndex(r => new { r.RecurringSalesInvoiceId, r.OccurrenceDate }).IsUnique();
        builder.HasIndex(r => r.SalesInvoiceId);
    }
}
