using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class JobGradeConfiguration : IEntityTypeConfiguration<JobGrade>
{
    public void Configure(EntityTypeBuilder<JobGrade> builder)
    {
        builder.ToTable("JobGrades", "hr");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Code).HasMaxLength(64).IsRequired();
        builder.Property(g => g.Name).HasMaxLength(300).IsRequired();
        builder.Property(g => g.ArabicName).HasMaxLength(300);
        builder.Property(g => g.Level).IsRequired();
        builder.Property(g => g.IsActive).IsRequired();

        builder.Property(g => g.CreatedAt).IsRequired();
        builder.Property(g => g.RowVersion).IsConcurrencyToken();

        builder.HasIndex(g => g.Code).IsUnique();
        builder.HasIndex(g => g.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
