using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CommitteeMeetingConfiguration : IEntityTypeConfiguration<CommitteeMeeting>
{
    public void Configure(EntityTypeBuilder<CommitteeMeeting> builder)
    {
        builder.ToTable("CommitteeMeetings", "hr");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.ScheduledAt).IsRequired();
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(m => m.QuorumRequired).IsRequired();

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasOne<Committee>().WithMany().HasForeignKey(m => m.CommitteeId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(m => m.CommitteeId);
        builder.HasIndex(m => m.ScheduledAt);
        builder.HasIndex(m => m.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
