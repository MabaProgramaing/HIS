using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class RosterEntryChangeLogConfiguration : IEntityTypeConfiguration<RosterEntryChangeLog>
{
    public void Configure(EntityTypeBuilder<RosterEntryChangeLog> builder)
    {
        builder.ToTable("RosterEntryChangeLogs", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ChangeReason).HasMaxLength(1000);
        builder.Property(c => c.ChangedAt).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<RosterEntry>().WithMany().HasForeignKey(c => c.RosterEntryId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.PreviousEmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.NewEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.RosterEntryId);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
