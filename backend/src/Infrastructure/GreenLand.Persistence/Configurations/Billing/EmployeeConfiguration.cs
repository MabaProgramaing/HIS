using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

/// <summary>Billing's own lightweight GL-tagging <see cref="Employee"/> -- a distinct table from HR's
/// own Employee record (see the entity's own doc comment).</summary>
public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("DimensionEmployees", "billing");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Code).HasMaxLength(32).IsRequired();
        builder.Property(e => e.Name).HasMaxLength(200).IsRequired();
        builder.Property(e => e.IsActive).IsRequired();

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasIndex(e => e.Code).IsUnique();
    }
}
