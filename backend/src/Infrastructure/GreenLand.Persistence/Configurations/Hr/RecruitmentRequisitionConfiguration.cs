using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class RecruitmentRequisitionConfiguration : IEntityTypeConfiguration<RecruitmentRequisition>
{
    public void Configure(EntityTypeBuilder<RecruitmentRequisition> builder)
    {
        builder.ToTable("RecruitmentRequisitions", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.RequisitionNumber).HasMaxLength(64).IsRequired();
        builder.Property(r => r.RequisitionType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.Justification).HasMaxLength(2000).IsRequired();
        builder.Property(r => r.Budget).HasPrecision(18, 2);
        builder.Property(r => r.ExpectedSalaryMin).HasPrecision(18, 2);
        builder.Property(r => r.ExpectedSalaryMax).HasPrecision(18, 2);
        builder.Property(r => r.Priority).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.RecruitmentChannel).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.CurrentApprovalStage).HasConversion<string>().HasMaxLength(20);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Position>().WithMany().HasForeignKey(r => r.PositionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.ReplacementEmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.HiringManagerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.RecruiterId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.RequisitionNumber).IsUnique();
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
