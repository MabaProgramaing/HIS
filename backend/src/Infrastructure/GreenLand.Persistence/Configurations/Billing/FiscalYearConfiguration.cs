using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class FiscalYearConfiguration : IEntityTypeConfiguration<FiscalYear>
{
    public void Configure(EntityTypeBuilder<FiscalYear> builder)
    {
        builder.ToTable("FiscalYears", "billing");

        builder.HasKey(y => y.Id);

        builder.Property(y => y.Code).HasMaxLength(32).IsRequired();
        builder.Property(y => y.Name).HasMaxLength(100).IsRequired();
        builder.Property(y => y.StartDate).IsRequired();
        builder.Property(y => y.EndDate).IsRequired();
        builder.Property(y => y.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.Property(y => y.CreatedAt).IsRequired();
        builder.Property(y => y.RowVersion).IsConcurrencyToken();

        builder.HasIndex(y => y.Code).IsUnique();
    }
}
