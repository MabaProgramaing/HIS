using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// The interchange protocol layer over <see cref="MedicationAlternative"/> (HIS-118, spec §40).
/// Every row hangs off the alternative rather than off a parallel aggregate, so there is one record
/// of which swaps this hospital approves.
/// </summary>
public sealed class InterchangeConditionConfiguration : IEntityTypeConfiguration<InterchangeCondition>
{
    public void Configure(EntityTypeBuilder<InterchangeCondition> builder)
    {
        builder.ToTable("InterchangeConditions", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ConditionType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationAlternative>().WithMany()
            .HasForeignKey(x => x.MedicationAlternativeId).OnDelete(DeleteBehavior.Cascade);

        // One condition of each kind per interchange: two minimum ages is a protocol that does not
        // say what it means.
        builder.HasIndex(x => new { x.MedicationAlternativeId, x.ConditionType })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class InterchangeDoseMappingConfiguration : IEntityTypeConfiguration<InterchangeDoseMapping>
{
    public void Configure(EntityTypeBuilder<InterchangeDoseMapping> builder)
    {
        builder.ToTable("InterchangeDoseMappings", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrderedDose).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.AlternativeDose).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationAlternative>().WithMany()
            .HasForeignKey(x => x.MedicationAlternativeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.OrderedDoseUnitItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.AlternativeDoseUnitItemId).OnDelete(DeleteBehavior.Restrict);

        // One mapping per ordered dose and unit. Two answers for "what does 40 mg become" is the one
        // thing a dose table may not have.
        builder.HasIndex(x => new { x.MedicationAlternativeId, x.OrderedDose, x.OrderedDoseUnitItemId })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class InterchangeApplicationConfiguration : IEntityTypeConfiguration<InterchangeApplication>
{
    public void Configure(EntityTypeBuilder<InterchangeApplication> builder)
    {
        builder.ToTable("InterchangeApplications", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrderedDose).HasPrecision(18, 4);
        builder.Property(x => x.MappedDose).HasPrecision(18, 4);
        builder.Property(x => x.OutsideProtocolReason).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyOrder>().WithMany()
            .HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.OrderedConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.DispensedConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationAlternative>().WithMany()
            .HasForeignKey(x => x.MedicationAlternativeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InterchangeDoseMapping>().WithMany()
            .HasForeignKey(x => x.InterchangeDoseMappingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SubstitutionAcknowledgement>().WithMany()
            .HasForeignKey(x => x.SubstitutionAcknowledgementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.AppliedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PharmacyOrderId);
        // "Which orders went outside protocol" is the audit question this record answers.
        builder.HasIndex(x => x.WasOutsideProtocol);
    }
}
