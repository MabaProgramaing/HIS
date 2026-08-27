using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkloadAssessmentConfiguration : IEntityTypeConfiguration<WorkloadAssessment>
{
    public void Configure(EntityTypeBuilder<WorkloadAssessment> builder)
    {
        builder.ToTable("WorkloadAssessments", "hr");

        builder.HasKey(w => w.Id);

        builder.Property(w => w.PeriodStart).IsRequired();
        builder.Property(w => w.PeriodEnd).IsRequired();

        builder.Property(w => w.PatientVolume).HasPrecision(18, 2);
        builder.Property(w => w.BedOccupancy).HasPrecision(18, 2);
        builder.Property(w => w.Admissions).HasPrecision(18, 2);
        builder.Property(w => w.ErVisits).HasPrecision(18, 2);
        builder.Property(w => w.Surgeries).HasPrecision(18, 2);
        builder.Property(w => w.Procedures).HasPrecision(18, 2);
        builder.Property(w => w.LabTests).HasPrecision(18, 2);
        builder.Property(w => w.ImagingStudies).HasPrecision(18, 2);
        builder.Property(w => w.NursingHours).HasPrecision(18, 2);
        builder.Property(w => w.PatientAcuityScore).HasPrecision(18, 2);
        builder.Property(w => w.ServiceDemandIndex).HasPrecision(18, 2);

        builder.Property(w => w.Notes).HasMaxLength(2000);

        builder.Property(w => w.CreatedAt).IsRequired();
        builder.Property(w => w.RowVersion).IsConcurrencyToken();

        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(w => w.OrgUnitId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(w => new { w.OrgUnitId, w.PeriodStart, w.PeriodEnd });
        builder.HasIndex(w => w.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
