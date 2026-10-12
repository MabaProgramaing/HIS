using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PatientChargePolicyConfiguration : IEntityTypeConfiguration<PatientChargePolicy>
{
    public void Configure(EntityTypeBuilder<PatientChargePolicy> builder)
    {
        builder.ToTable("PatientChargePolicies", "billing");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<PriceList>().WithMany().HasForeignKey(p => p.DefaultPriceListId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaxCode>().WithMany().HasForeignKey(p => p.DefaultTaxCodeId).OnDelete(DeleteBehavior.Restrict);
    }
}
