using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkforceEstablishmentConfiguration : IEntityTypeConfiguration<WorkforceEstablishment>
{
    public void Configure(EntityTypeBuilder<WorkforceEstablishment> builder)
    {
        builder.ToTable("WorkforceEstablishments", "hr");

        builder.HasKey(w => w.Id);

        builder.Property(w => w.ApprovedHeadcount).IsRequired();
        builder.Property(w => w.BudgetedSalaryTotal).HasPrecision(18, 2);
        builder.Property(w => w.EffectiveFrom).IsRequired();
        builder.Property(w => w.IsActive).IsRequired();

        builder.Property(w => w.CreatedAt).IsRequired();
        builder.Property(w => w.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(w => w.FacilityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(w => w.OrgUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Job>().WithMany().HasForeignKey(w => w.JobId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(w => new { w.FacilityId, w.OrgUnitId, w.JobId });
        builder.HasIndex(w => w.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
