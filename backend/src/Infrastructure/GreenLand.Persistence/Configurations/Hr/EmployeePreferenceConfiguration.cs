using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeePreferenceConfiguration : IEntityTypeConfiguration<EmployeePreference>
{
    public void Configure(EntityTypeBuilder<EmployeePreference> builder)
    {
        builder.ToTable("EmployeePreferences", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(p => p.PreferredOrgUnitId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.EmployeeId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
