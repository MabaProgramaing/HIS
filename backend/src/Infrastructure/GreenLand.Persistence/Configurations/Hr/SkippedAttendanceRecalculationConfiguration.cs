using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class SkippedAttendanceRecalculationConfiguration : IEntityTypeConfiguration<SkippedAttendanceRecalculation>
{
    public void Configure(EntityTypeBuilder<SkippedAttendanceRecalculation> builder)
    {
        builder.ToTable("SkippedAttendanceRecalculations", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.AttendanceDate).IsRequired();
        builder.Property(s => s.DetectedAt).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<RawAttendanceTransaction>().WithMany().HasForeignKey(s => s.RawAttendanceTransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.EmployeeId, s.AttendanceDate });
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
