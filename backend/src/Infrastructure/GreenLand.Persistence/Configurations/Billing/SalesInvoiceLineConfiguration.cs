using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class SalesInvoiceLineConfiguration : IEntityTypeConfiguration<SalesInvoiceLine>
{
    public void Configure(EntityTypeBuilder<SalesInvoiceLine> builder)
    {
        builder.ToTable("SalesInvoiceLines", "billing");

        PricedSalesMapping.ConfigureLine(builder);

        builder.Property(l => l.SalesInvoiceId).IsRequired();

        builder.HasOne<Account>().WithMany().HasForeignKey(l => l.RevenueAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesOrderLine>().WithMany().HasForeignKey(l => l.SalesOrderLineId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.SalesInvoiceId, l.LineNumber }).IsUnique();
        builder.HasIndex(l => l.RevenueAccountId);
        builder.HasIndex(l => l.SalesOrderLineId);
    }
}
