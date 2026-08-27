using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CommitteeMeetingAttendeeConfiguration : IEntityTypeConfiguration<CommitteeMeetingAttendee>
{
    public void Configure(EntityTypeBuilder<CommitteeMeetingAttendee> builder)
    {
        builder.ToTable("CommitteeMeetingAttendees", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.RecordedAt).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<CommitteeMeeting>().WithMany().HasForeignKey(a => a.CommitteeMeetingId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.CommitteeMeetingId, a.EmployeeId }).IsUnique();
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
