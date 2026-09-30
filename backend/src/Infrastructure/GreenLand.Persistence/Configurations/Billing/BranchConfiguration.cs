using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("Branches", "billing");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.Code).HasMaxLength(32).IsRequired();
        builder.Property(b => b.Name).HasMaxLength(200).IsRequired();
        builder.Property(b => b.IsActive).IsRequired();

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasIndex(b => b.Code).IsUnique();
    }
}
