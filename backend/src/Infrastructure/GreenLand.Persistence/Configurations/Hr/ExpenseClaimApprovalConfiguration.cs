using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ExpenseClaimApprovalConfiguration : IEntityTypeConfiguration<ExpenseClaimApproval>
{
    public void Configure(EntityTypeBuilder<ExpenseClaimApproval> builder)
    {
        builder.ToTable("ExpenseClaimApprovals", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Stage).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Decision).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Comments).HasMaxLength(1000);
        builder.Property(a => a.DecidedAt).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<ExpenseClaim>().WithMany().HasForeignKey(a => a.ExpenseClaimId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.ApproverId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.ExpenseClaimId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
