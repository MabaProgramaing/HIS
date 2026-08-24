using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeeDependentConfiguration : IEntityTypeConfiguration<EmployeeDependent>
{
    public void Configure(EntityTypeBuilder<EmployeeDependent> builder)
    {
        builder.ToTable("EmployeeDependents", "hr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.FullName).HasMaxLength(256).IsRequired();
        builder.Property(d => d.Relationship).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(d => d.NationalId).HasMaxLength(64);
        builder.Property(d => d.IsActive).IsRequired();

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(d => d.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => d.EmployeeId);
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
