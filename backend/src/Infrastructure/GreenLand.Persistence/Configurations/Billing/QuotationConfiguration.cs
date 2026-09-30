using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class QuotationConfiguration : IEntityTypeConfiguration<Quotation>
{
    public void Configure(EntityTypeBuilder<Quotation> builder)
    {
        builder.ToTable("Quotations", "billing");

        PricedSalesMapping.ConfigureDocument(builder);

        builder.Property(q => q.Number).HasMaxLength(64).IsRequired();
        builder.Property(q => q.Revision).IsRequired();
        builder.Property(q => q.QuotationDate).IsRequired();
        builder.Property(q => q.ValidUntil).IsRequired();
        builder.Property(q => q.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.HasOne<Quotation>().WithMany().HasForeignKey(q => q.PreviousRevisionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesOrder>().WithMany().HasForeignKey(q => q.SalesOrderId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(q => q.Lines)
            .WithOne()
            .HasForeignKey(l => l.QuotationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(q => q.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(q => new { q.Number, q.Revision }).IsUnique();
        builder.HasIndex(q => q.Status);
    }
}

public sealed class QuotationLineConfiguration : IEntityTypeConfiguration<QuotationLine>
{
    public void Configure(EntityTypeBuilder<QuotationLine> builder)
    {
        builder.ToTable("QuotationLines", "billing");

        PricedSalesMapping.ConfigureLine(builder);

        builder.Property(l => l.QuotationId).IsRequired();
        builder.HasOne<Account>().WithMany().HasForeignKey(l => l.RevenueAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.QuotationId, l.LineNumber }).IsUnique();
    }
}
