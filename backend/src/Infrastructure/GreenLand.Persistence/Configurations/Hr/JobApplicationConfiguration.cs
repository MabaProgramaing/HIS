using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> builder)
    {
        builder.ToTable("JobApplications", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.ApplicationNumber).HasMaxLength(64).IsRequired();
        builder.Property(a => a.Stage).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.RejectionReason).HasMaxLength(1000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Candidate>().WithMany().HasForeignKey(a => a.CandidateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecruitmentRequisition>().WithMany().HasForeignKey(a => a.RequisitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.HiredEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.ApplicationNumber).IsUnique();
        builder.HasIndex(a => a.RequisitionId);
        builder.HasIndex(a => a.CandidateId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
