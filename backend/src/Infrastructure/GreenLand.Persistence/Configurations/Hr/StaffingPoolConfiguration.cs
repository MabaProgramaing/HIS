using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class StaffingPoolConfiguration : IEntityTypeConfiguration<StaffingPool>
{
    public void Configure(EntityTypeBuilder<StaffingPool> builder)
    {
        builder.ToTable("StaffingPools", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.IsActive).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => p.Name);
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
