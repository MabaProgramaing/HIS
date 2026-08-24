using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class AttendanceAdjustmentRequestConfiguration : IEntityTypeConfiguration<AttendanceAdjustmentRequest>
{
    public void Configure(EntityTypeBuilder<AttendanceAdjustmentRequest> builder)
    {
        builder.ToTable("AttendanceAdjustmentRequests", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.AttendanceDate).IsRequired();
        builder.Property(r => r.AdjustmentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(r => r.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.CurrentStage).HasConversion<string>().HasMaxLength(20);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.EmployeeId, r.AttendanceDate });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
