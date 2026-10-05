using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ClinicalNoteTemplateConfiguration : IEntityTypeConfiguration<ClinicalNoteTemplate>
{
    public void Configure(EntityTypeBuilder<ClinicalNoteTemplate> builder)
    {
        builder.ToTable("ClinicalNoteTemplates", "emr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).HasMaxLength(200).IsRequired();
        builder.Property(t => t.NoteType).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(t => t.Specialty).HasMaxLength(100);
        builder.Property(t => t.Department).HasMaxLength(100);
        builder.Property(t => t.RequiresCosignature).IsRequired();
        builder.Property(t => t.IsActive).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(t => t.SpecialtyItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(t => t.DepartmentItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.NoteType);
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
