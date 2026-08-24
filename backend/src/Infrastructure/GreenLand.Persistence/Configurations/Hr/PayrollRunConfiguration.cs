using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PayrollRunConfiguration : IEntityTypeConfiguration<PayrollRun>
{
    public void Configure(EntityTypeBuilder<PayrollRun> builder)
    {
        builder.ToTable("PayrollRuns", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PayrollRunNumber).HasMaxLength(50).IsRequired();
        builder.Property(r => r.RunType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(r => r.PayPeriodStart).IsRequired();
        builder.Property(r => r.PayPeriodEnd).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(r => r.CurrentApprovalStage).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.HasExceptions).IsRequired();
        builder.Property(r => r.ExceptionSummary).HasMaxLength(4000);
        builder.Property(r => r.RejectionReason).HasMaxLength(1000);
        builder.Property(r => r.CancellationReason).HasMaxLength(1000);
        builder.Property(r => r.ReversalReason).HasMaxLength(1000);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(r => r.FacilityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PayrollRun>().WithMany().HasForeignKey(r => r.AdjustsPayrollRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PayrollRun>().WithMany().HasForeignKey(r => r.ReversalOfPayrollRunId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.PayrollRunNumber).IsUnique();
        builder.HasIndex(r => new { r.PayPeriodStart, r.PayPeriodEnd });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
