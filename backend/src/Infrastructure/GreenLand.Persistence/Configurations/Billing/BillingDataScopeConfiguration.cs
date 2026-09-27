using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BillingDataScopeConfiguration : IEntityTypeConfiguration<BillingDataScope>
{
    public void Configure(EntityTypeBuilder<BillingDataScope> builder)
    {
        builder.ToTable("BillingDataScopes", "billing");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Branch>().WithMany().HasForeignKey(s => s.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);

        // One scope row per user.
        builder.HasIndex(s => s.UserId).IsUnique();
    }
}
