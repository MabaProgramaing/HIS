using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OppeEvaluationConfiguration : IEntityTypeConfiguration<OppeEvaluation>
{
    public void Configure(EntityTypeBuilder<OppeEvaluation> builder)
    {
        builder.ToTable("OppeEvaluations", "hr");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(o => o.OverallResult).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.MetricsSummary).HasMaxLength(4000);
        builder.Property(o => o.Notes).HasMaxLength(2000);

        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(o => o.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(o => o.ReviewerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(o => o.EmployeeId);
        builder.HasIndex(o => o.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
