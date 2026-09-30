using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CreditControlPolicyConfiguration : IEntityTypeConfiguration<CreditControlPolicy>
{
    public void Configure(EntityTypeBuilder<CreditControlPolicy> builder)
    {
        builder.ToTable("CreditControlPolicies", "billing");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.LimitAction).HasConversion<string>().HasMaxLength(24).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();
    }
}

public sealed class CreditLimitApprovalConfiguration : IEntityTypeConfiguration<CreditLimitApproval>
{
    public void Configure(EntityTypeBuilder<CreditLimitApproval> builder)
    {
        builder.ToTable("CreditLimitApprovals", "billing");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.DocumentType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(a => a.DocumentNumber).HasMaxLength(64).IsRequired();
        builder.Property(a => a.DocumentAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(a => a.ExposureAtRequest).HasPrecision(18, 4).IsRequired();
        builder.Property(a => a.CreditLimitAtRequest).HasPrecision(18, 4).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(a => a.RequestedAt).IsRequired();
        builder.Property(a => a.DecisionReason).HasMaxLength(1000);
        builder.Ignore(a => a.ExcessAmount);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Customer>().WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.DocumentType, a.DocumentId });
        builder.HasIndex(a => a.CustomerId);
        builder.HasIndex(a => a.Status);
    }
}
