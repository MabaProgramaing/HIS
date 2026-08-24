using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PayslipLineConfiguration : IEntityTypeConfiguration<PayslipLine>
{
    public void Configure(EntityTypeBuilder<PayslipLine> builder)
    {
        builder.ToTable("PayslipLines", "hr");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.ComponentCodeSnapshot).HasMaxLength(32).IsRequired();
        builder.Property(l => l.ComponentNameSnapshot).HasMaxLength(200).IsRequired();
        builder.Property(l => l.ComponentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(l => l.Amount).HasPrecision(18, 2).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Payslip>().WithMany().HasForeignKey(l => l.PayslipId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PayrollComponent>().WithMany().HasForeignKey(l => l.PayrollComponentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.PayslipId);
        builder.HasIndex(l => l.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
