using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class RosterConflictConfiguration : IEntityTypeConfiguration<RosterConflict>
{
    public void Configure(EntityTypeBuilder<RosterConflict> builder)
    {
        builder.ToTable("RosterConflicts", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Type).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(c => c.Severity).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(1000).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<RosterPeriod>().WithMany().HasForeignKey(c => c.RosterPeriodId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<RosterEntry>().WithMany().HasForeignKey(c => c.RosterEntryId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.RosterPeriodId);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
