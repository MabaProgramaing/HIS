using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class RawAttendanceTransactionConfiguration : IEntityTypeConfiguration<RawAttendanceTransaction>
{
    public void Configure(EntityTypeBuilder<RawAttendanceTransaction> builder)
    {
        builder.ToTable("RawAttendanceTransactions", "hr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.PunchTimestamp).IsRequired();
        builder.Property(t => t.PunchType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.Source).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(t => t.Location).HasMaxLength(200);
        builder.Property(t => t.RawData).HasMaxLength(4000);
        builder.Property(t => t.ReceivedAt).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<BiometricDevice>().WithMany().HasForeignKey(t => t.DeviceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(t => t.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => new { t.EmployeeId, t.PunchTimestamp });
        builder.HasIndex(t => t.ImportBatchId);
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
