using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// One antimicrobial course per pharmacy order (spec §23; HIS-089). The unique index is filtered on
/// live rows so a soft-deleted course does not block recording a new one for the same order.
/// </summary>
public sealed class AntimicrobialCourseConfiguration : IEntityTypeConfiguration<AntimicrobialCourse>
{
    public void Configure(EntityTypeBuilder<AntimicrobialCourse> builder)
    {
        builder.ToTable("AntimicrobialCourses", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.StartDate).IsRequired();
        builder.Property(x => x.StopReason).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.IsDeEscalated).IsRequired();
        builder.Property(x => x.IsSwitchedToOral).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.IsActive);

        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.IndicationItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LaboratoryResult>().WithMany().HasForeignKey(x => x.CultureLaboratoryResultId).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => x.PharmacyOrderId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PatientId, x.StartDate });
        builder.HasIndex(x => x.StopDate);
    }
}

/// <summary>One active stewardship policy per facility (spec §23; HIS-089).</summary>
public sealed class AntimicrobialPolicyConfiguration : IEntityTypeConfiguration<AntimicrobialPolicy>
{
    public void Configure(EntityTypeBuilder<AntimicrobialPolicy> builder)
    {
        builder.ToTable("AntimicrobialPolicies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.AuthorizationThreshold).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ReviewIntervalDays).IsRequired();
        builder.Property(x => x.MaxDurationDays).IsRequired();
        builder.Property(x => x.RequireIndication).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.FacilityId)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"IsActive\" = true");
    }
}
