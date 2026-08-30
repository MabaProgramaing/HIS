using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PerformanceReviewConfiguration : IEntityTypeConfiguration<PerformanceReview>
{
    public void Configure(EntityTypeBuilder<PerformanceReview> builder)
    {
        builder.ToTable("PerformanceReviews", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.ReviewType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(r => r.PeriodStart).IsRequired();
        builder.Property(r => r.PeriodEnd).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.GoalsScore).HasPrecision(4, 2);
        builder.Property(r => r.CompetenciesScore).HasPrecision(4, 2);
        builder.Property(r => r.BehaviorScore).HasPrecision(4, 2);
        builder.Property(r => r.AttendanceScore).HasPrecision(4, 2);
        builder.Property(r => r.OverallScore).HasPrecision(4, 2);
        builder.Property(r => r.ManagerComments).HasMaxLength(2000);
        builder.Property(r => r.EmployeeComments).HasMaxLength(2000);
        builder.Property(r => r.SelfGoalsScore).HasPrecision(4, 2);
        builder.Property(r => r.SelfCompetenciesScore).HasPrecision(4, 2);
        builder.Property(r => r.SelfBehaviorScore).HasPrecision(4, 2);
        builder.Property(r => r.SelfAttendanceScore).HasPrecision(4, 2);
        builder.Property(r => r.SelfAssessmentComments).HasMaxLength(2000);
        builder.Property(r => r.SelfAssessmentSkipped).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PerformanceReviewCycle>().WithMany().HasForeignKey(r => r.CycleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.ReviewerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.EmployeeId, r.CycleId });
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
