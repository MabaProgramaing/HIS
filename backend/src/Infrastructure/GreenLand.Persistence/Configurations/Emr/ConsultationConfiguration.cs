using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ConsultationConfiguration : IEntityTypeConfiguration<Consultation>
{
    public void Configure(EntityTypeBuilder<Consultation> builder)
    {
        builder.ToTable("Consultations", "emr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.PatientId).IsRequired();
        builder.Property(c => c.EncounterId).IsRequired();
        builder.Property(c => c.ReferralId);
        builder.Property(c => c.RequestingProviderId).IsRequired();
        builder.Property(c => c.RequestedSpecialty).HasMaxLength(200).IsRequired();
        builder.Property(c => c.ClinicalQuestion).HasMaxLength(1000).IsRequired();
        builder.Property(c => c.Priority).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.ConsultantId);
        builder.Property(c => c.Response).HasMaxLength(2000);
        builder.Property(c => c.Recommendations).HasMaxLength(2000);
        builder.Property(c => c.FollowUpInstructions).HasMaxLength(1000);
        builder.Property(c => c.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.RequestedAt).IsRequired();
        builder.Property(c => c.RespondedAt);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(c => c.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(c => c.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Referral>().WithMany().HasForeignKey(c => c.ReferralId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.RequestingProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.ConsultantId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.RequestedSpecialtyItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.DeclineCancelReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.PatientId, c.Status });
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
