using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CompetencyAssessmentConfiguration : IEntityTypeConfiguration<CompetencyAssessment>
{
    public void Configure(EntityTypeBuilder<CompetencyAssessment> builder)
    {
        builder.ToTable("CompetencyAssessments", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.AssessmentMethod).HasMaxLength(200);
        builder.Property(a => a.Score).HasPrecision(5, 2);
        builder.Property(a => a.Result).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Level).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Evidence).HasMaxLength(2000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Competency>().WithMany().HasForeignKey(a => a.CompetencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.AssessorId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.EmployeeId, a.CompetencyId });
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
