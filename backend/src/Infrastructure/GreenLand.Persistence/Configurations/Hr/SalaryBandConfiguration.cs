using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class SalaryBandConfiguration : IEntityTypeConfiguration<SalaryBand>
{
    public void Configure(EntityTypeBuilder<SalaryBand> builder)
    {
        builder.ToTable("SalaryBands", "hr");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.MinSalary).HasPrecision(18, 2).IsRequired();
        builder.Property(b => b.MidSalary).HasPrecision(18, 2).IsRequired();
        builder.Property(b => b.MaxSalary).HasPrecision(18, 2).IsRequired();
        builder.Property(b => b.IsActive).IsRequired();

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasOne<JobGrade>().WithMany().HasForeignKey(b => b.JobGradeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Facility>().WithMany().HasForeignKey(b => b.FacilityId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => new { b.JobGradeId, b.FacilityId }).IsUnique();
        builder.HasIndex(b => b.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
