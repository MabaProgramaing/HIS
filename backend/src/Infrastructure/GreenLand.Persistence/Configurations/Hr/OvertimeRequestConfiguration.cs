using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OvertimeRequestConfiguration : IEntityTypeConfiguration<OvertimeRequest>
{
    public void Configure(EntityTypeBuilder<OvertimeRequest> builder)
    {
        builder.ToTable("OvertimeRequests", "hr");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(o => o.OvertimeDate).IsRequired();
        builder.Property(o => o.RequestedHours).HasPrecision(5, 2).IsRequired();
        builder.Property(o => o.Reason).HasMaxLength(1000);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(o => o.ApprovalComments).HasMaxLength(1000);

        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(o => o.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(o => o.RequestedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(o => o.ApproverId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(o => new { o.EmployeeId, o.OvertimeDate });
        builder.HasIndex(o => o.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
