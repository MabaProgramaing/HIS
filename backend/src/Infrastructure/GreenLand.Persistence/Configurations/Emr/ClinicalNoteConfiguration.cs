using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ClinicalNoteConfiguration : IEntityTypeConfiguration<ClinicalNote>
{
    public void Configure(EntityTypeBuilder<ClinicalNote> builder)
    {
        builder.ToTable("ClinicalNotes", "emr");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.PatientId).IsRequired();
        builder.Property(n => n.EncounterId).IsRequired();
        builder.Property(n => n.NoteType).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(n => n.TemplateVersionId);
        builder.Property(n => n.Title).HasMaxLength(300).IsRequired();
        builder.Property(n => n.NoteText).IsRequired();
        builder.Property(n => n.StructuredDataJson);
        builder.Property(n => n.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(n => n.Author).IsRequired();
        builder.Property(n => n.AuthoredAt).IsRequired();
        builder.Property(n => n.SignedBy);
        builder.Property(n => n.SignedAt);
        builder.Property(n => n.CosignedBy);
        builder.Property(n => n.CosignedAt);
        builder.Property(n => n.EnteredInErrorReason).HasMaxLength(1000);

        builder.Property(n => n.CreatedAt).IsRequired();
        builder.Property(n => n.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(n => n.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Encounter>()
            .WithMany()
            .HasForeignKey(n => n.EncounterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalNoteTemplateVersion>()
            .WithMany()
            .HasForeignKey(n => n.TemplateVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(n => n.Author)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(n => n.SignedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(n => n.CosignedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(n => new { n.PatientId, n.AuthoredAt });
        builder.HasIndex(n => n.EncounterId);
        builder.HasIndex(n => n.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
