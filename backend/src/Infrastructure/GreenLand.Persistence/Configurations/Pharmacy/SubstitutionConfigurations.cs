using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Substitution rules and prescriber acknowledgement (spec §40; HIS-097).</summary>
public sealed class SubstitutionRuleConfiguration : IEntityTypeConfiguration<SubstitutionRule>
{
    public void Configure(EntityTypeBuilder<SubstitutionRule> builder)
    {
        builder.ToTable("SubstitutionRules", "pharmacy");

        builder.Property(r => r.Scope).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(r => r.Decision).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(r => r.AlternativeType).HasConversion<string>().HasMaxLength(30);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(r => r.ApprovedByUserId).OnDelete(DeleteBehavior.Restrict);

        // ScopeEntityId points at a concept, a substitution group or a catalog item depending on the
        // scope, so it carries no foreign key -- one column cannot reference three tables, and
        // splitting it into three nullable columns would let a rule name two things at once.
        builder.HasIndex(r => new { r.Scope, r.ScopeEntityId, r.IsActive });
        builder.HasIndex(r => new { r.FacilityId, r.IsActive });
    }
}

public sealed class SubstitutionAcknowledgementConfiguration : IEntityTypeConfiguration<SubstitutionAcknowledgement>
{
    public void Configure(EntityTypeBuilder<SubstitutionAcknowledgement> builder)
    {
        builder.ToTable("SubstitutionAcknowledgements", "pharmacy");

        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.AlternativeType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.DecisionNote).HasMaxLength(2000);
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.Ignore(a => a.Allows);

        builder.HasOne<PharmacyOrder>().WithMany()
            .HasForeignKey(a => a.PharmacyOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(a => a.OrderedConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(a => a.ProposedConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(a => a.ReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PrescriberClarification>().WithMany()
            .HasForeignKey(a => a.PrescriberClarificationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(a => a.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(a => a.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);

        // The dispense asks "has the prescriber agreed to this swap on this order", so that is the index.
        builder.HasIndex(a => new { a.PharmacyOrderId, a.OrderedConceptId, a.ProposedConceptId, a.Status });
    }
}
