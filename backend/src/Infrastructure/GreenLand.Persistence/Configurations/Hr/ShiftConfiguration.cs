using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ShiftConfiguration : IEntityTypeConfiguration<Shift>
{
    public void Configure(EntityTypeBuilder<Shift> builder)
    {
        builder.ToTable("Shifts", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Code).HasMaxLength(32).IsRequired();
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.Property(s => s.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.StartTime).IsRequired();
        builder.Property(s => s.EndTime).IsRequired();
        builder.Property(s => s.CrossesMidnight).IsRequired();
        builder.Property(s => s.BreakMinutes).IsRequired();
        builder.Property(s => s.GracePeriodMinutes).IsRequired();
        builder.Property(s => s.MinimumHours).HasPrecision(5, 2).IsRequired();
        builder.Property(s => s.MaximumHours).HasPrecision(5, 2).IsRequired();
        builder.Property(s => s.WeekendDay1).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.WeekendDay2).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.IsActive).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(s => s.FacilityId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.Code).IsUnique();
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
