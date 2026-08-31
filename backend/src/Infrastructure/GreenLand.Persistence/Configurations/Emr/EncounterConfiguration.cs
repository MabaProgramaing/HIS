using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class EncounterConfiguration : IEntityTypeConfiguration<Encounter>
{
    public void Configure(EntityTypeBuilder<Encounter> builder)
    {
        builder.ToTable("Encounters", "emr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.PatientId).IsRequired();
        builder.Property(e => e.EncounterType).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(e => e.Reason).HasMaxLength(500).IsRequired();
        builder.Property(e => e.ChiefComplaint).HasMaxLength(1000);
        builder.Property(e => e.StartedAt).IsRequired();
        builder.Property(e => e.Facility).HasMaxLength(200).IsRequired();
        builder.Property(e => e.Department).HasMaxLength(200);
        builder.Property(e => e.Location).HasMaxLength(200);
        builder.Property(e => e.Disposition).HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.DispositionNotes).HasMaxLength(1000);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(e => e.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        // ProviderId is deliberately NOT a foreign key -- not every encounter has an HR-tracked provider,
        // and the two candidate targets (Employee, the HR clinical-staff record; AppUser, the login/identity
        // account) are different tables with unrelated Id spaces. A real FK to AppUsers slipped in here
        // previously (see git history: "feat(emr): add Phase 2 patient clinical foundation") even though
        // the domain type never declared that relationship -- it silently 500'd/DbUpdateException'd on any
        // ProviderId that wasn't coincidentally also a valid AppUser.Id, including every real Employee id.
        // Kept as a plain, indexed column instead so callers (e.g. spec §131/§132's HR/EMR privilege check
        // in OpenEncounterCommandHandler) can resolve it against Employee at the Application layer without
        // the database enforcing a relationship nobody asked for. See migration DropEncounterProviderAppUserFk.
        builder.HasIndex(e => e.ProviderId);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(e => e.DepartmentItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(e => e.FacilityItemId).OnDelete(DeleteBehavior.Restrict);

        // A department board reads by department and time, so the two travel together.
        builder.HasIndex(e => new { e.DepartmentItemId, e.StartedAt });

        builder.HasIndex(e => new { e.PatientId, e.StartedAt });
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
