using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class AttendanceAdjustmentApprovalConfiguration : IEntityTypeConfiguration<AttendanceAdjustmentApproval>
{
    public void Configure(EntityTypeBuilder<AttendanceAdjustmentApproval> builder)
    {
        builder.ToTable("AttendanceAdjustmentApprovals", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Stage).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Decision).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Comments).HasMaxLength(2000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<AttendanceAdjustmentRequest>().WithMany().HasForeignKey(a => a.AttendanceAdjustmentRequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.ApproverId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.AttendanceAdjustmentRequestId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
