using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CompetencyConfiguration : IEntityTypeConfiguration<Competency>
{
    public void Configure(EntityTypeBuilder<Competency> builder)
    {
        builder.ToTable("Competencies", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(50).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(300).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(2000);
        builder.Property(c => c.Type).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasIndex(c => c.Code).IsUnique();
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
