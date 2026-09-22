using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class TaxGroupConfiguration : IEntityTypeConfiguration<TaxGroup>
{
    public void Configure(EntityTypeBuilder<TaxGroup> builder)
    {
        builder.ToTable("TaxGroups", "billing");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Code).HasMaxLength(32).IsRequired();
        builder.Property(g => g.Name).HasMaxLength(200).IsRequired();
        builder.Property(g => g.IsActive).IsRequired();

        builder.Property(g => g.CreatedAt).IsRequired();
        builder.Property(g => g.RowVersion).IsConcurrencyToken();

        builder.HasIndex(g => g.Code).IsUnique();

        builder.HasMany(g => g.Members)
            .WithOne()
            .HasForeignKey(m => m.TaxGroupId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(g => g.Members)
            .HasField("_members")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
