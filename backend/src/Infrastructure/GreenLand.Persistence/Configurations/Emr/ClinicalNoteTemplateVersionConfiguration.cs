using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ClinicalNoteTemplateVersionConfiguration : IEntityTypeConfiguration<ClinicalNoteTemplateVersion>
{
    public void Configure(EntityTypeBuilder<ClinicalNoteTemplateVersion> builder)
    {
        builder.ToTable("ClinicalNoteTemplateVersions", "emr");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.ClinicalNoteTemplateId).IsRequired();
        builder.Property(v => v.VersionNumber).IsRequired();
        builder.Property(v => v.FieldDefinitionsJson).IsRequired();
        builder.Property(v => v.PublishedAt).IsRequired();
        builder.Property(v => v.IsActive).IsRequired();

        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalNoteTemplate>()
            .WithMany()
            .HasForeignKey(v => v.ClinicalNoteTemplateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(v => new { v.ClinicalNoteTemplateId, v.VersionNumber }).IsUnique();
        builder.HasIndex(v => v.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
