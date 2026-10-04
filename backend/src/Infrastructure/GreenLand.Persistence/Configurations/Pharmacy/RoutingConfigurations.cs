using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Per-weekday opening hours (spec §4; HIS-091). One row per day at most.</summary>
public sealed class PharmacyLocationHoursConfiguration : IEntityTypeConfiguration<PharmacyLocationHours>
{
    public void Configure(EntityTypeBuilder<PharmacyLocationHours> builder)
    {
        builder.ToTable("PharmacyLocationHours", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Day).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.OpensAt).IsRequired();
        builder.Property(x => x.ClosesAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.CrossesMidnight);

        builder.HasIndex(x => new { x.PharmacyLocationId, x.Day }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

/// <summary>An ordered routing rule (spec §4, §14; HIS-091).</summary>
public sealed class RoutingRuleConfiguration : IEntityTypeConfiguration<RoutingRule>
{
    public void Configure(EntityTypeBuilder<RoutingRule> builder)
    {
        builder.ToTable("RoutingRules", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Sequence).IsRequired();
        builder.Property(x => x.EncounterType).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.MedicationClass).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.RequiresTargetOpen).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.TargetPharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.IsActive, x.Sequence });
    }
}

/// <summary>An action taken while the pharmacy was closed (spec §14; HIS-091).</summary>
public sealed class AfterHoursEventConfiguration : IEntityTypeConfiguration<AfterHoursEvent>
{
    public void Configure(EntityTypeBuilder<AfterHoursEvent> builder)
    {
        builder.ToTable("AfterHoursEvents", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Action).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.HoursSummary).HasMaxLength(200);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.OverrideReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PharmacyLocationId, x.OccurredAt });
        builder.HasIndex(x => x.UserId);
    }
}
