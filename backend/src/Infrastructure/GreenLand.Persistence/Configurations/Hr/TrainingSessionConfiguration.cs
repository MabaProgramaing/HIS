using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class TrainingSessionConfiguration : IEntityTypeConfiguration<TrainingSession>
{
    public void Configure(EntityTypeBuilder<TrainingSession> builder)
    {
        builder.ToTable("TrainingSessions", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.DeliveryMode).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.StartDate).IsRequired();
        builder.Property(s => s.EndDate).IsRequired();
        builder.Property(s => s.Location).HasMaxLength(300);
        builder.Property(s => s.InstructorName).HasMaxLength(200);
        builder.Property(s => s.Cost).HasPrecision(18, 2);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<TrainingCourse>().WithMany().HasForeignKey(s => s.CourseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.CourseId);
        builder.HasIndex(s => s.Status);
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
