using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class StaffingPoolMemberConfiguration : IEntityTypeConfiguration<StaffingPoolMember>
{
    public void Configure(EntityTypeBuilder<StaffingPoolMember> builder)
    {
        builder.ToTable("StaffingPoolMembers", "hr");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.JoinedAt).IsRequired();
        builder.Property(m => m.IsActive).IsRequired();

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasOne<StaffingPool>().WithMany().HasForeignKey(m => m.StaffingPoolId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(m => m.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(m => m.StaffingPoolId);
        builder.HasIndex(m => m.EmployeeId);
        builder.HasIndex(m => m.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
