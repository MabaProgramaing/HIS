using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CommissionRuleConfiguration : IEntityTypeConfiguration<CommissionRule>
{
    public void Configure(EntityTypeBuilder<CommissionRule> builder)
    {
        builder.ToTable("CommissionRules", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.MinimumRevenue).HasPrecision(18, 4).IsRequired();
        builder.Property(r => r.CommissionPercentage).HasPrecision(5, 2).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Salesperson>().WithMany().HasForeignKey(r => r.SalespersonId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.SalespersonId, r.MinimumRevenue }).IsUnique();
    }
}
