using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeePreferredShiftConfiguration : IEntityTypeConfiguration<EmployeePreferredShift>
{
    public void Configure(EntityTypeBuilder<EmployeePreferredShift> builder)
    {
        builder.ToTable("EmployeePreferredShifts", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<EmployeePreference>().WithMany().HasForeignKey(s => s.EmployeePreferenceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Shift>().WithMany().HasForeignKey(s => s.ShiftId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.EmployeePreferenceId);
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
