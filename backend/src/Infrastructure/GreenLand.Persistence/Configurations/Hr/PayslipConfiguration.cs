using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PayslipConfiguration : IEntityTypeConfiguration<Payslip>
{
    public void Configure(EntityTypeBuilder<Payslip> builder)
    {
        builder.ToTable("Payslips", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.BaseSalarySnapshot).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.Currency).HasMaxLength(3);
        builder.Property(p => p.GrossEarnings).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.TotalDeductions).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.TotalEmployerContributions).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.NetPay).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.YtdGrossEarnings).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.YtdTotalDeductions).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.YtdNetPay).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.VoidReason).HasMaxLength(1000);
        builder.Property(p => p.ReverseReason).HasMaxLength(1000);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<PayrollRun>().WithMany().HasForeignKey(p => p.PayrollRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Position>().WithMany().HasForeignKey(p => p.PositionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.PayrollRunId, p.EmployeeId }).IsUnique();
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
