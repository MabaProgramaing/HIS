using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeeUnavailablePeriodConfiguration : IEntityTypeConfiguration<EmployeeUnavailablePeriod>
{
    public void Configure(EntityTypeBuilder<EmployeeUnavailablePeriod> builder)
    {
        builder.ToTable("EmployeeUnavailablePeriods", "hr");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.StartDate).IsRequired();
        builder.Property(u => u.EndDate).IsRequired();
        builder.Property(u => u.Reason).HasMaxLength(500);

        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.RowVersion).IsConcurrencyToken();

        builder.HasOne<EmployeePreference>().WithMany().HasForeignKey(u => u.EmployeePreferenceId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(u => u.EmployeePreferenceId);
        builder.HasIndex(u => u.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
