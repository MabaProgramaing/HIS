using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class CarePlanConfiguration : IEntityTypeConfiguration<CarePlan>
{
    public void Configure(EntityTypeBuilder<CarePlan> builder)
    {
        builder.ToTable("CarePlans", "emr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.PatientId).IsRequired();
        builder.Property(c => c.EncounterId);
        builder.Property(c => c.ProblemDescription).HasMaxLength(500).IsRequired();
        builder.Property(c => c.Goal).HasMaxLength(500).IsRequired();
        builder.Property(c => c.Target).HasMaxLength(500);
        builder.Property(c => c.OutcomeInstrumentCode).HasMaxLength(32);
        builder.Property(c => c.OutcomeTargetScore).HasPrecision(9, 2);
        builder.Property(c => c.Intervention).HasMaxLength(2000).IsRequired();
        builder.Property(c => c.ResponsiblePersonId);
        builder.Property(c => c.ResponsibleTeam).HasMaxLength(200);
        builder.Property(c => c.PlannedDate);
        builder.Property(c => c.ReviewDate);
        builder.Property(c => c.Progress).HasMaxLength(2000);
        builder.Property(c => c.Outcome).HasMaxLength(2000);
        builder.Property(c => c.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.CreatedByUserId).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(c => c.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(c => c.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.ResponsiblePersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.ResponsibleTeamItemId).OnDelete(DeleteBehavior.Restrict);

        // Care plans are read by owning team.
        builder.HasIndex(x => x.ResponsibleTeamItemId);

        builder.HasIndex(c => new { c.PatientId, c.Status });
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
