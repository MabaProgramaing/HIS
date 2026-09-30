using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Look-alike governance and the controls a facility puts in front of a risky medicine
/// (spec §21; HIS-086).
/// </summary>
public sealed class LasaGroupConfiguration : IEntityTypeConfiguration<LasaGroup>
{
    public void Configure(EntityTypeBuilder<LasaGroup> builder)
    {
        builder.ToTable("LasaGroups", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ApprovedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Members).WithOne()
            .HasForeignKey(m => m.LasaGroupId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Members).HasField("_members").UsePropertyAccessMode(PropertyAccessMode.Field);

        // One code per facility; the enterprise group and a facility's may share a code.
        builder.HasIndex(x => new { x.Code, x.FacilityId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.FacilityId, x.IsActive });
    }
}

public sealed class LasaGroupMemberConfiguration : IEntityTypeConfiguration<LasaGroupMember>
{
    public void Configure(EntityTypeBuilder<LasaGroupMember> builder)
    {
        builder.ToTable("LasaGroupMembers", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.TallManName).HasMaxLength(200);
        builder.Property(x => x.DisplayOrder).IsRequired();

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);

        // A medicine appears once in a group, and the lookup is "which groups is it in".
        builder.HasIndex(x => new { x.LasaGroupId, x.MedicationConceptId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.MedicationConceptId);
    }
}

public sealed class HighAlertPolicyConfiguration : IEntityTypeConfiguration<HighAlertPolicy>
{
    public void Configure(EntityTypeBuilder<HighAlertPolicy> builder)
    {
        builder.ToTable("HighAlertPolicies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.MedicationClass).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Control).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.AllowOverride).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        // One rule per class per facility, and one enterprise rule per class.
        builder.HasIndex(x => new { x.FacilityId, x.MedicationClass }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class HighAlertOverrideConfiguration : IEntityTypeConfiguration<HighAlertOverride>
{
    public void Configure(EntityTypeBuilder<HighAlertOverride> builder)
    {
        builder.ToTable("HighAlertOverrides", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.MedicationClass).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Control).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Comment).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Dispense>().WithMany().HasForeignKey(x => x.DispenseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.OverriddenByUserId).OnDelete(DeleteBehavior.Restrict);

        // The report's own shape: by location and class, over a window.
        builder.HasIndex(x => new { x.PharmacyLocationId, x.MedicationClass });
        builder.HasIndex(x => x.DispenseId);
        builder.HasIndex(x => x.OverriddenAt);
    }
}
