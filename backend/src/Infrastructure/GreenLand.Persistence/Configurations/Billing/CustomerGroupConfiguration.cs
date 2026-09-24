using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CustomerGroupConfiguration : IEntityTypeConfiguration<CustomerGroup>
{
    public void Configure(EntityTypeBuilder<CustomerGroup> builder)
    {
        builder.ToTable("CustomerGroups", "billing");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Code).HasMaxLength(32).IsRequired();
        builder.Property(g => g.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(g => g.NameAr).HasMaxLength(200);
        builder.Property(g => g.IsActive).IsRequired();

        builder.Property(g => g.CreatedAt).IsRequired();
        builder.Property(g => g.RowVersion).IsConcurrencyToken();

        builder.HasIndex(g => g.Code).IsUnique();
    }
}
