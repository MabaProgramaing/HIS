using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.ToTable("Organizations", "hr");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.Code).HasMaxLength(64).IsRequired();
        builder.Property(o => o.Name).HasMaxLength(300).IsRequired();
        builder.Property(o => o.ArabicName).HasMaxLength(300);
        builder.Property(o => o.LegalName).HasMaxLength(300);
        builder.Property(o => o.Country).HasMaxLength(100);
        builder.Property(o => o.IsActive).IsRequired();

        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.RowVersion).IsConcurrencyToken();

        builder.HasIndex(o => o.Code).IsUnique();
        builder.HasIndex(o => o.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
