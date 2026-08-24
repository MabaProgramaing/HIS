using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class RosterPeriodConfiguration : IEntityTypeConfiguration<RosterPeriod>
{
    public void Configure(EntityTypeBuilder<RosterPeriod> builder)
    {
        builder.ToTable("RosterPeriods", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.PeriodStart).IsRequired();
        builder.Property(p => p.PeriodEnd).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(p => p.OrgUnitId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.OrgUnitId, p.PeriodStart });
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
