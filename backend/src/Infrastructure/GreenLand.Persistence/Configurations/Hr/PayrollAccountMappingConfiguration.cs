using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PayrollAccountMappingConfiguration : IEntityTypeConfiguration<PayrollAccountMapping>
{
    public void Configure(EntityTypeBuilder<PayrollAccountMapping> builder)
    {
        builder.ToTable("PayrollAccountMappings", "hr");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.ComponentType).HasConversion<string>().HasMaxLength(30);
        builder.Property(m => m.AccountCode).HasMaxLength(50).IsRequired();
        builder.Property(m => m.AccountName).HasMaxLength(200).IsRequired();
        builder.Property(m => m.IsActive).IsRequired();

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasOne<PayrollComponent>().WithMany().HasForeignKey(m => m.PayrollComponentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CostCenter>().WithMany().HasForeignKey(m => m.CostCenterId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(m => m.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
