using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class PhysiotherapyAssessmentConfiguration : IEntityTypeConfiguration<PhysiotherapyAssessment>
{
    public void Configure(EntityTypeBuilder<PhysiotherapyAssessment> builder)
    {
        builder.ToTable("PhysiotherapyAssessments", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ContentJson).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AssessedBy).OnDelete(DeleteBehavior.Restrict);

        // One assessment per visit.
        builder.HasIndex(x => x.EncounterId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.PatientId);
    }
}
