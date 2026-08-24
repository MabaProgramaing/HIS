using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class RosterRequirementConfiguration : IEntityTypeConfiguration<RosterRequirement>
{
    public void Configure(EntityTypeBuilder<RosterRequirement> builder)
    {
        builder.ToTable("RosterRequirements", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.DayOfWeek).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.MinimumCount).IsRequired();
        builder.Property(r => r.IsActive).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(r => r.OrgUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Shift>().WithMany().HasForeignKey(r => r.ShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Job>().WithMany().HasForeignKey(r => r.JobId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.OrgUnitId, r.ShiftId });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
