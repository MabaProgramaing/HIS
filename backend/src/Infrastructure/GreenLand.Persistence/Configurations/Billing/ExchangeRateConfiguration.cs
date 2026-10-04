using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> builder)
    {
        builder.ToTable("ExchangeRates", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(r => r.Rate).HasPrecision(18, 8).IsRequired();
        builder.Property(r => r.EffectiveDate).IsRequired();
        builder.Property(r => r.Source).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.RateType).IsRequired().HasConversion<string>().HasMaxLength(16);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        // A currency can have at most one rate per effective date -- the application layer looks up
        // "most recent rate on/before the entry date" (spec §45), which only makes sense if dates
        // per currency are unique.
        builder.HasIndex(r => new { r.CurrencyCode, r.EffectiveDate, r.RateType }).IsUnique();
    }
}
