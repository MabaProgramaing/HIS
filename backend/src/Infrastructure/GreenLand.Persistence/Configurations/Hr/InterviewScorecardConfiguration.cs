using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class InterviewScorecardConfiguration : IEntityTypeConfiguration<InterviewScorecard>
{
    public void Configure(EntityTypeBuilder<InterviewScorecard> builder)
    {
        builder.ToTable("InterviewScorecards", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Comments).HasMaxLength(2000);
        builder.Property(s => s.Recommendation).HasConversion<string>().HasMaxLength(30).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Interview>().WithMany().HasForeignKey(s => s.InterviewId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.InterviewId, s.EmployeeId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
