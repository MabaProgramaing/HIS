using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CommitteeDecisionConfiguration : IEntityTypeConfiguration<CommitteeDecision>
{
    public void Configure(EntityTypeBuilder<CommitteeDecision> builder)
    {
        builder.ToTable("CommitteeDecisions", "hr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.CaseReferenceType).HasMaxLength(64).IsRequired();
        builder.Property(d => d.DecisionSummary).HasMaxLength(4000).IsRequired();
        builder.Property(d => d.DecisionOutcome).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(d => d.DecidedAt).IsRequired();

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<CommitteeMeeting>().WithMany().HasForeignKey(d => d.CommitteeMeetingId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(d => d.RecordedByEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => d.CommitteeMeetingId);
        builder.HasIndex(d => new { d.CaseReferenceType, d.CaseReferenceId });
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
