using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PositionConfiguration : IEntityTypeConfiguration<Position>
{
    public void Configure(EntityTypeBuilder<Position> builder)
    {
        builder.ToTable("Positions", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).HasMaxLength(64).IsRequired();
        builder.Property(p => p.Fte).HasPrecision(4, 2).IsRequired();
        builder.Property(p => p.BudgetedSalary).HasPrecision(18, 2);
        builder.Property(p => p.EmploymentType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.IsTemporary).IsRequired();
        builder.Property(p => p.IsActingRole).IsRequired();
        builder.Property(p => p.IsBudgeted).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();
        builder.Property(p => p.EffectiveDate);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Job>().WithMany().HasForeignKey(p => p.JobId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Facility>().WithMany().HasForeignKey(p => p.FacilityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(p => p.OrgUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CostCenter>().WithMany().HasForeignKey(p => p.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JobGrade>().WithMany().HasForeignKey(p => p.JobGradeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Position>().WithMany().HasForeignKey(p => p.ReportingPositionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Position>().WithMany().HasForeignKey(p => p.FunctionalManagerPositionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.Code).IsUnique();
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
