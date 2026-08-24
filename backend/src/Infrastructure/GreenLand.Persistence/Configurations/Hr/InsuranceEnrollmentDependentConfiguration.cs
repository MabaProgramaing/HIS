using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class InsuranceEnrollmentDependentConfiguration : IEntityTypeConfiguration<InsuranceEnrollmentDependent>
{
    public void Configure(EntityTypeBuilder<InsuranceEnrollmentDependent> builder)
    {
        builder.ToTable("InsuranceEnrollmentDependents", "hr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<InsuranceEnrollment>().WithMany().HasForeignKey(d => d.InsuranceEnrollmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<EmployeeDependent>().WithMany().HasForeignKey(d => d.EmployeeDependentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.InsuranceEnrollmentId, d.EmployeeDependentId }).IsUnique();
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
