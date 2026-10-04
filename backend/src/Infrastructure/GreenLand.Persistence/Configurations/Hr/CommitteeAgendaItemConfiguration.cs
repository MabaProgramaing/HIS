using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

/// <summary>
/// One thing a committee meeting is meeting about (HIS-117). Shaped exactly like
/// <see cref="CommitteeDecisionConfiguration"/>, including the generic case-reference index, because
/// it is the same convention for the same reason.
/// </summary>
public sealed class CommitteeAgendaItemConfiguration : IEntityTypeConfiguration<CommitteeAgendaItem>
{
    public void Configure(EntityTypeBuilder<CommitteeAgendaItem> builder)
    {
        builder.ToTable("CommitteeAgendaItems", "hr");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.CaseReferenceType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CommitteeMeeting>().WithMany()
            .HasForeignKey(x => x.CommitteeMeetingId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CommitteeDecision>().WithMany()
            .HasForeignKey(x => x.CommitteeDecisionId).OnDelete(DeleteBehavior.Restrict);

        // One case appears once on one agenda. Tabling the same request twice is how a committee
        // decides it twice and leaves the first decision unexplained.
        builder.HasIndex(x => new { x.CommitteeMeetingId, x.CaseReferenceType, x.CaseReferenceId })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(x => new { x.CaseReferenceType, x.CaseReferenceId });
    }
}
