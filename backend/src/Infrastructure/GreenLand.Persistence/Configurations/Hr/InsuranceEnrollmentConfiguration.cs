using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class InsuranceEnrollmentConfiguration : IEntityTypeConfiguration<InsuranceEnrollment>
{
    public void Configure(EntityTypeBuilder<InsuranceEnrollment> builder)
    {
        builder.ToTable("InsuranceEnrollments", "hr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.StartDate).IsRequired();
        builder.Property(e => e.EmployeeContribution).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.EmployerContribution).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.CardNumber).HasMaxLength(100);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.ApprovedBy).HasMaxLength(256);
        builder.Property(e => e.RejectionReason).HasMaxLength(1000);
        builder.Property(e => e.TerminationReason).HasMaxLength(1000);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InsurancePlan>().WithMany().HasForeignKey(e => e.InsurancePlanId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.EmployeeId);
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
