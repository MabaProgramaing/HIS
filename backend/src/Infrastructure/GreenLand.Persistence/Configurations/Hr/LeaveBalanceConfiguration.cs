using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class LeaveBalanceConfiguration : IEntityTypeConfiguration<LeaveBalance>
{
    public void Configure(EntityTypeBuilder<LeaveBalance> builder)
    {
        builder.ToTable("LeaveBalances", "hr");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.PolicyYear).IsRequired();
        builder.Property(b => b.OpeningBalance).HasPrecision(6, 2).IsRequired();
        builder.Property(b => b.AccruedToDate).HasPrecision(6, 2).IsRequired();
        builder.Property(b => b.AdjustedToDate).HasPrecision(6, 2).IsRequired();
        builder.Property(b => b.ReservedToDate).HasPrecision(6, 2).IsRequired();
        builder.Property(b => b.ConsumedToDate).HasPrecision(6, 2).IsRequired();
        builder.Property(b => b.ExpiredToDate).HasPrecision(6, 2).IsRequired();
        builder.Property(b => b.EncashedToDate).HasPrecision(6, 2).IsRequired();
        builder.Property(b => b.RemainingBalance).HasPrecision(6, 2).IsRequired();

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(b => b.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LeaveType>().WithMany().HasForeignKey(b => b.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => new { b.EmployeeId, b.LeaveTypeId, b.PolicyYear }).IsUnique();
        builder.HasIndex(b => b.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
