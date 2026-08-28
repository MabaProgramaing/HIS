using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeeCompetencyConfiguration : IEntityTypeConfiguration<EmployeeCompetency>
{
    public void Configure(EntityTypeBuilder<EmployeeCompetency> builder)
    {
        builder.ToTable("EmployeeCompetencies", "hr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.AchievedLevel).HasConversion<string>().HasMaxLength(20);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Competency>().WithMany().HasForeignKey(e => e.CompetencyId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.EmployeeId, e.CompetencyId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
