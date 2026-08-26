using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class StaffingPoolEligibleDepartmentConfiguration : IEntityTypeConfiguration<StaffingPoolEligibleDepartment>
{
    public void Configure(EntityTypeBuilder<StaffingPoolEligibleDepartment> builder)
    {
        builder.ToTable("StaffingPoolEligibleDepartments", "hr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<StaffingPool>().WithMany().HasForeignKey(d => d.StaffingPoolId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(d => d.OrgUnitId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.StaffingPoolId, d.OrgUnitId });
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
