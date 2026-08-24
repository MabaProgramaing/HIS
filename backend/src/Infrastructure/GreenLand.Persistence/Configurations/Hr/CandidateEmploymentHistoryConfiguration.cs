using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CandidateEmploymentHistoryConfiguration : IEntityTypeConfiguration<CandidateEmploymentHistory>
{
    public void Configure(EntityTypeBuilder<CandidateEmploymentHistory> builder)
    {
        builder.ToTable("CandidateEmploymentHistories", "hr");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.EmployerName).HasMaxLength(300).IsRequired();
        builder.Property(h => h.JobTitle).HasMaxLength(200).IsRequired();
        builder.Property(h => h.Responsibilities).HasMaxLength(4000);

        builder.Property(h => h.CreatedAt).IsRequired();
        builder.Property(h => h.RowVersion).IsConcurrencyToken();

        builder.HasOne<Candidate>().WithMany().HasForeignKey(h => h.CandidateId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(h => h.CandidateId);
        builder.HasIndex(h => h.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
