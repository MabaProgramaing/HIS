using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeePreferredDayOffConfiguration : IEntityTypeConfiguration<EmployeePreferredDayOff>
{
    public void Configure(EntityTypeBuilder<EmployeePreferredDayOff> builder)
    {
        builder.ToTable("EmployeePreferredDaysOff", "hr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.DayOfWeek).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<EmployeePreference>().WithMany().HasForeignKey(d => d.EmployeePreferenceId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(d => d.EmployeePreferenceId);
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
