using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class ProfitCenterConfiguration : IEntityTypeConfiguration<ProfitCenter>
{
    public void Configure(EntityTypeBuilder<ProfitCenter> builder)
    {
        builder.ToTable("ProfitCenters", "billing");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).HasMaxLength(32).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => p.Code).IsUnique();
    }
}
