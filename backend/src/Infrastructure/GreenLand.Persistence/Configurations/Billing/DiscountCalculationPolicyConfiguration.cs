using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class DiscountCalculationPolicyConfiguration : IEntityTypeConfiguration<DiscountCalculationPolicy>
{
    public void Configure(EntityTypeBuilder<DiscountCalculationPolicy> builder)
    {
        builder.ToTable("DiscountCalculationPolicies", "billing");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Direction).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(p => p.FirstStage).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(p => p.SecondStage).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(p => p.ThirdStage).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(p => p.TaxBase).HasConversion<string>().HasMaxLength(16).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => p.Direction).IsUnique();
    }
}
