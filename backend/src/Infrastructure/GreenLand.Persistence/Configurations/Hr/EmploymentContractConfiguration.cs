using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmploymentContractConfiguration : IEntityTypeConfiguration<EmploymentContract>
{
    public void Configure(EntityTypeBuilder<EmploymentContract> builder)
    {
        builder.ToTable("EmploymentContracts", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ContractNumber).HasMaxLength(64).IsRequired();
        builder.Property(c => c.ContractType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.RevisionType).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Version).IsRequired();
        builder.Property(c => c.BaseSalary).HasPrecision(18, 2);
        builder.Property(c => c.AllowancesTotal).HasPrecision(18, 2);
        builder.Property(c => c.WorkHoursPerWeek).HasPrecision(5, 2);
        builder.Property(c => c.Currency).HasMaxLength(3);
        builder.Property(c => c.EmployeeSignedBy).HasMaxLength(256);
        builder.Property(c => c.HrSignedBy).HasMaxLength(256);
        builder.Property(c => c.TerminationReason).HasMaxLength(1024);
        builder.Property(c => c.Clauses).HasMaxLength(8000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Position>().WithMany().HasForeignKey(c => c.PositionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EmploymentContract>().WithMany().HasForeignKey(c => c.SupersedesContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalaryStep>().WithMany().HasForeignKey(c => c.SalaryStepId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.ContractNumber).IsUnique();
        builder.HasIndex(c => c.EmployeeId);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
