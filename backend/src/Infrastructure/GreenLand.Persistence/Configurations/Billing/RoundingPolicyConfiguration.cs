using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class RoundingPolicyConfiguration : IEntityTypeConfiguration<RoundingPolicy>
{
    public void Configure(EntityTypeBuilder<RoundingPolicy> builder)
    {
        builder.ToTable("RoundingPolicies", "billing");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.PriceMethod).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(p => p.LineMethod).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(p => p.InvoiceMethod).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(p => p.TaxMethod).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(p => p.ExchangeRateMethod).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(p => p.CurrencyMethod).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(p => p.CashRoundingIncrement).HasPrecision(18, 4);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();
    }
}
