using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class LeavePolicyConfiguration : IEntityTypeConfiguration<LeavePolicy>
{
    public void Configure(EntityTypeBuilder<LeavePolicy> builder)
    {
        builder.ToTable("LeavePolicies", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.EffectiveFrom).IsRequired();
        builder.Property(p => p.EmployeeType).HasConversion<string>().HasMaxLength(30);
        builder.Property(p => p.Gender).HasConversion<string>().HasMaxLength(10);
        builder.Property(p => p.AnnualEntitlementDays).HasPrecision(6, 2).IsRequired();
        builder.Property(p => p.AccrualFrequency).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.AccrualAmountPerPeriod).HasPrecision(6, 2).IsRequired();
        builder.Property(p => p.RequiresProbationComplete).IsRequired();
        builder.Property(p => p.MinRequestDays).HasPrecision(6, 2);
        builder.Property(p => p.MaxRequestDays).HasPrecision(6, 2);
        builder.Property(p => p.CarryForwardAllowed).IsRequired();
        builder.Property(p => p.CarryForwardMaxDays).HasPrecision(6, 2);
        builder.Property(p => p.RequiresAttachmentAboveDays).HasPrecision(6, 2);
        builder.Property(p => p.RequiresHrApproval).IsRequired();
        builder.Property(p => p.AllowEncashment).IsRequired();
        builder.Property(p => p.MaxEncashmentDaysPerYear).HasPrecision(6, 2);
        builder.Property(p => p.AllowNegativeBalance).IsRequired();
        builder.Property(p => p.MaxNegativeBalanceDays).HasPrecision(6, 2);
        builder.Property(p => p.IsActive).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<LeaveType>().WithMany().HasForeignKey(p => p.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Facility>().WithMany().HasForeignKey(p => p.FacilityId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.LeaveTypeId);
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
