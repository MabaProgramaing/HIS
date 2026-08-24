using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PrivilegeRequestConfiguration : IEntityTypeConfiguration<PrivilegeRequest>
{
    public void Configure(EntityTypeBuilder<PrivilegeRequest> builder)
    {
        builder.ToTable("PrivilegeRequests", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PrivilegeType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.Justification).HasMaxLength(2000).IsRequired();
        builder.Property(r => r.SupportingEvidence).HasMaxLength(2000);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.CurrentApprovalStage).HasConversion<string>().HasMaxLength(30);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalPrivilege>().WithMany().HasForeignKey(r => r.ClinicalPrivilegeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.EmployeeId);
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
