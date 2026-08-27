using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OffboardingCaseConfiguration : IEntityTypeConfiguration<OffboardingCase>
{
    public void Configure(EntityTypeBuilder<OffboardingCase> builder)
    {
        builder.ToTable("OffboardingCases", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.TerminationReason).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(c => c.NoticeDate).IsRequired();
        builder.Property(c => c.LastWorkingDate).IsRequired();
        builder.Property(c => c.InitiatedBy).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(c => c.ExitInterviewNotes).HasMaxLength(4000);
        builder.Property(c => c.ExitInterviewManagerFeedback).HasMaxLength(4000);
        builder.Property(c => c.ExitInterviewWorkEnvironmentFeedback).HasMaxLength(4000);
        builder.Property(c => c.ExitInterviewCompensationFeedback).HasMaxLength(4000);
        builder.Property(c => c.ExitInterviewCareerFeedback).HasMaxLength(4000);
        builder.Property(c => c.KnowledgeTransferNotes).HasMaxLength(4000);
        builder.Property(c => c.RehireNotes).HasMaxLength(2000);
        builder.Property(c => c.ClosureNotes).HasMaxLength(2000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PayrollRun>().WithMany().HasForeignKey(c => c.FinalSettlementPayrollRunId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.EmployeeId);
        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
