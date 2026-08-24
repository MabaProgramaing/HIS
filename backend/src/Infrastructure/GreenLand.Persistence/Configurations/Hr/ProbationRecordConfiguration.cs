using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ProbationRecordConfiguration : IEntityTypeConfiguration<ProbationRecord>
{
    public void Configure(EntityTypeBuilder<ProbationRecord> builder)
    {
        builder.ToTable("ProbationRecords", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PeriodMonths).IsRequired();
        builder.Property(r => r.ExtensionCount).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EmploymentContract>().WithMany().HasForeignKey(r => r.ContractId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.EmployeeId);
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
