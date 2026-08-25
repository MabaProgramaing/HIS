using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class SuccessionCandidateConfiguration : IEntityTypeConfiguration<SuccessionCandidate>
{
    public void Configure(EntityTypeBuilder<SuccessionCandidate> builder)
    {
        builder.ToTable("SuccessionCandidates", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ReadinessLevel).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(c => c.PotentialRating).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.RetentionRisk).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.DevelopmentNeeds).HasMaxLength(2000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<SuccessionPlan>().WithMany().HasForeignKey(c => c.PlanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.PlanId);
        builder.HasIndex(c => c.EmployeeId);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
