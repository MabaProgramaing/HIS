using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmploymentAssignmentConfiguration : IEntityTypeConfiguration<EmploymentAssignment>
{
    public void Configure(EntityTypeBuilder<EmploymentAssignment> builder)
    {
        builder.ToTable("EmploymentAssignments", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Fte).HasPrecision(4, 2).IsRequired();
        builder.Property(a => a.ChangeReason).HasMaxLength(500);
        builder.Property(a => a.ChangeType).HasConversion<string>().HasMaxLength(30);
        builder.Property(a => a.EffectiveFrom).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Position>().WithMany().HasForeignKey(a => a.PositionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.ManagerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.EmployeeId, a.EffectiveFrom });
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
