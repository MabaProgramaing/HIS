using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CalibrationAdjustmentConfiguration : IEntityTypeConfiguration<CalibrationAdjustment>
{
    public void Configure(EntityTypeBuilder<CalibrationAdjustment> builder)
    {
        builder.ToTable("CalibrationAdjustments", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.OriginalScore).HasPrecision(4, 2).IsRequired();
        builder.Property(a => a.AdjustedScore).HasPrecision(4, 2).IsRequired();
        builder.Property(a => a.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.AdjustedAt).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<CalibrationSession>().WithMany().HasForeignKey(a => a.SessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PerformanceReview>().WithMany().HasForeignKey(a => a.PerformanceReviewId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.AdjustedById).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.SessionId);
        builder.HasIndex(a => a.PerformanceReviewId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
