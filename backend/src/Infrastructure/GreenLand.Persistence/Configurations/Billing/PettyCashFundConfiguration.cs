using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PettyCashFundConfiguration : IEntityTypeConfiguration<PettyCashFund>
{
    public void Configure(EntityTypeBuilder<PettyCashFund> builder)
    {
        builder.ToTable("PettyCashFunds", "billing");

        builder.HasKey(f => f.Id);
        builder.HasOne<Company>().WithMany().HasForeignKey(f => f.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(f => f.CompanyId);

        builder.Property(f => f.Code).HasMaxLength(32).IsRequired();
        builder.Property(f => f.Name).HasMaxLength(200).IsRequired();
        builder.Property(f => f.CustodianName).HasMaxLength(200).IsRequired();
        builder.Property(f => f.ImprestAmount).HasPrecision(18, 4).IsRequired();

        builder.Property(f => f.CreatedAt).IsRequired();
        builder.Property(f => f.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(f => f.FundAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(f => f.Code).IsUnique();
    }
}
