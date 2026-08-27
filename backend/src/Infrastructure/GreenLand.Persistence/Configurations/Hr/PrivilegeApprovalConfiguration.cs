using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PrivilegeApprovalConfiguration : IEntityTypeConfiguration<PrivilegeApproval>
{
    public void Configure(EntityTypeBuilder<PrivilegeApproval> builder)
    {
        builder.ToTable("PrivilegeApprovals", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Stage).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.Decision).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Comments).HasMaxLength(2000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<PrivilegeRequest>().WithMany().HasForeignKey(a => a.PrivilegeRequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.ApproverId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CommitteeDecision>().WithMany().HasForeignKey(a => a.CommitteeDecisionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.PrivilegeRequestId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
