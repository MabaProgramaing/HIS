using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class FppeEvaluationConfiguration : IEntityTypeConfiguration<FppeEvaluation>
{
    public void Configure(EntityTypeBuilder<FppeEvaluation> builder)
    {
        builder.ToTable("FppeEvaluations", "hr");

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Reason).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(f => f.Results).HasMaxLength(2000);
        builder.Property(f => f.Conditions).HasMaxLength(2000);
        builder.Property(f => f.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(f => f.FinalDecision).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(f => f.CreatedAt).IsRequired();
        builder.Property(f => f.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(f => f.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(f => f.ReviewerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PrivilegeRequest>().WithMany().HasForeignKey(f => f.RelatedPrivilegeRequestId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(f => f.EmployeeId);
        builder.HasIndex(f => f.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
