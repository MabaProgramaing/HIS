using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("AttendanceRecords", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.AttendanceDate).IsRequired();
        builder.Property(r => r.WorkingMinutes).IsRequired();
        builder.Property(r => r.RequiredMinutes).IsRequired();
        builder.Property(r => r.LateMinutes).IsRequired();
        builder.Property(r => r.EarlyLeaveMinutes).IsRequired();
        builder.Property(r => r.OvertimeMinutes).IsRequired();
        builder.Property(r => r.NightMinutes).IsRequired();
        builder.Property(r => r.WeekendMinutes).IsRequired();
        builder.Property(r => r.HolidayMinutes).IsRequired();
        builder.Property(r => r.BreakMinutes).IsRequired();
        builder.Property(r => r.HasMissingPunch).IsRequired();
        builder.Property(r => r.IsAbsent).IsRequired();
        builder.Property(r => r.IsHoliday).IsRequired();
        builder.Property(r => r.IsWeekend).IsRequired();
        builder.Property(r => r.IsOnApprovedLeave).IsRequired();
        builder.Property(r => r.LastCalculatedAt).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Shift>().WithMany().HasForeignKey(r => r.ShiftId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.EmployeeId, r.AttendanceDate }).IsUnique();
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
