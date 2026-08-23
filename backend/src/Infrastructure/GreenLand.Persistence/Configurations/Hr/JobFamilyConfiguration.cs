using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class JobFamilyConfiguration : IEntityTypeConfiguration<JobFamily>
{
    public void Configure(EntityTypeBuilder<JobFamily> builder)
    {
        builder.ToTable("JobFamilies", "hr");

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Code).HasMaxLength(64).IsRequired();
        builder.Property(f => f.Name).HasMaxLength(300).IsRequired();
        builder.Property(f => f.ArabicName).HasMaxLength(300);
        builder.Property(f => f.IsActive).IsRequired();

        builder.Property(f => f.CreatedAt).IsRequired();
        builder.Property(f => f.RowVersion).IsConcurrencyToken();

        builder.HasIndex(f => f.Code).IsUnique();
        builder.HasIndex(f => f.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
