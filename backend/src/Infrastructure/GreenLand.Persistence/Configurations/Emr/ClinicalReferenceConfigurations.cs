using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

// The clinical reference foundation shares one file: seven small configurations with the same
// shape (unique codes, bilingual names, filtered soft-delete index, search indexes).

public sealed class ClinicalCatalogConfiguration : IEntityTypeConfiguration<ClinicalCatalog>
{
    public void Configure(EntityTypeBuilder<ClinicalCatalog> builder)
    {
        builder.ToTable("ClinicalCatalogs", "emr");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).IsRequired().HasMaxLength(100);
        builder.Property(c => c.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(c => c.NameAr).HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasIndex(c => c.Code).IsUnique();
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class ClinicalCatalogItemConfiguration : IEntityTypeConfiguration<ClinicalCatalogItem>
{
    public void Configure(EntityTypeBuilder<ClinicalCatalogItem> builder)
    {
        builder.ToTable("ClinicalCatalogItems", "emr");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.CatalogId).IsRequired();
        builder.Property(i => i.Code).IsRequired().HasMaxLength(100);
        builder.Property(i => i.NameEn).IsRequired().HasMaxLength(300);
        builder.Property(i => i.NameAr).HasMaxLength(300);
        builder.Property(i => i.DescriptionEn).HasMaxLength(1000);
        builder.Property(i => i.DescriptionAr).HasMaxLength(1000);
        builder.Property(i => i.SynonymsCsv).HasMaxLength(1000);
        builder.Property(i => i.StandardCode).HasMaxLength(100);
        builder.Property(i => i.CodingSystem).HasMaxLength(200);

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalCatalog>().WithMany()
            .HasForeignKey(i => i.CatalogId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(i => i.ParentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => new { i.CatalogId, i.Code }).IsUnique();
        builder.HasIndex(i => new { i.CatalogId, i.IsActive });
        builder.HasIndex(i => i.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class DiagnosisDefinitionConfiguration : IEntityTypeConfiguration<DiagnosisDefinition>
{
    public void Configure(EntityTypeBuilder<DiagnosisDefinition> builder)
    {
        builder.ToTable("DiagnosisDefinitions", "emr");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Code).IsRequired().HasMaxLength(50);
        builder.Property(d => d.NameEn).IsRequired().HasMaxLength(500);
        builder.Property(d => d.NameAr).HasMaxLength(500);
        builder.Property(d => d.Chapter).HasMaxLength(200);
        builder.Property(d => d.SynonymsCsv).HasMaxLength(1000);
        builder.Property(d => d.StandardCode).HasMaxLength(50);
        builder.Property(d => d.CodingSystem).HasMaxLength(200);
        builder.Property(d => d.CodingSystemVersion).HasMaxLength(20);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasIndex(d => d.Code).IsUnique();
        builder.HasIndex(d => d.IsActive);
        // Billing filters to billable leaves; the picker does not. Both read this table hard once
        // it holds a full ICD release.
        builder.HasIndex(d => new { d.IsActive, d.IsBillable });
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class MedicationDefinitionConfiguration : IEntityTypeConfiguration<MedicationDefinition>
{
    public void Configure(EntityTypeBuilder<MedicationDefinition> builder)
    {
        builder.ToTable("MedicationDefinitions", "emr");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Code).IsRequired().HasMaxLength(50);
        builder.Property(m => m.NameEn).IsRequired().HasMaxLength(300);
        builder.Property(m => m.NameAr).HasMaxLength(300);
        builder.Property(m => m.GenericName).HasMaxLength(300);
        builder.Property(m => m.BrandName).HasMaxLength(300);
        builder.Property(m => m.Form).HasMaxLength(100);
        builder.Property(m => m.Strength).HasMaxLength(100);
        builder.Property(m => m.DefaultRouteCode).HasMaxLength(100);
        builder.Property(m => m.DefaultDoseUnitCode).HasMaxLength(100);
        builder.Property(m => m.SynonymsCsv).HasMaxLength(1000);
        builder.Property(m => m.StandardCode).HasMaxLength(100);
        builder.Property(m => m.CodingSystem).HasMaxLength(200);

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasIndex(m => m.Code).IsUnique();
        builder.HasIndex(m => m.IsActive);
        builder.HasIndex(m => m.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class ProcedureDefinitionConfiguration : IEntityTypeConfiguration<ProcedureDefinition>
{
    public void Configure(EntityTypeBuilder<ProcedureDefinition> builder)
    {
        builder.ToTable("ProcedureDefinitions", "emr");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.Property(p => p.NameEn).IsRequired().HasMaxLength(500);
        builder.Property(p => p.NameAr).HasMaxLength(500);
        builder.Property(p => p.Category).HasMaxLength(200);
        builder.Property(p => p.Specialty).HasMaxLength(200);
        builder.Property(p => p.SynonymsCsv).HasMaxLength(1000);
        builder.Property(p => p.StandardCode).HasMaxLength(100);
        builder.Property(p => p.CodingSystem).HasMaxLength(200);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => p.Code).IsUnique();
        builder.HasIndex(p => p.IsActive);
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class LabTestDefinitionConfiguration : IEntityTypeConfiguration<LabTestDefinition>
{
    public void Configure(EntityTypeBuilder<LabTestDefinition> builder)
    {
        builder.ToTable("LabTestDefinitions", "emr");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Code).IsRequired().HasMaxLength(50);
        builder.Property(l => l.NameEn).IsRequired().HasMaxLength(300);
        builder.Property(l => l.NameAr).HasMaxLength(300);
        builder.Property(l => l.Category).HasMaxLength(200);
        builder.Property(l => l.SpecimenType).HasMaxLength(100);
        builder.Property(l => l.DefaultUnitCode).HasMaxLength(50);
        builder.Property(l => l.ReferenceRangeLow).HasMaxLength(50);
        builder.Property(l => l.ReferenceRangeHigh).HasMaxLength(50);
        builder.Property(l => l.SynonymsCsv).HasMaxLength(1000);
        builder.Property(l => l.StandardCode).HasMaxLength(100);
        builder.Property(l => l.CodingSystem).HasMaxLength(200);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasIndex(l => l.Code).IsUnique();
        builder.HasIndex(l => l.IsActive);
        builder.HasIndex(l => l.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class RadiologyStudyDefinitionConfiguration : IEntityTypeConfiguration<RadiologyStudyDefinition>
{
    public void Configure(EntityTypeBuilder<RadiologyStudyDefinition> builder)
    {
        builder.ToTable("RadiologyStudyDefinitions", "emr");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.Property(r => r.NameEn).IsRequired().HasMaxLength(300);
        builder.Property(r => r.NameAr).HasMaxLength(300);
        builder.Property(r => r.Modality).IsRequired().HasMaxLength(20);
        builder.Property(r => r.BodyRegion).HasMaxLength(200);
        builder.Property(r => r.SynonymsCsv).HasMaxLength(1000);
        builder.Property(r => r.StandardCode).HasMaxLength(100);
        builder.Property(r => r.CodingSystem).HasMaxLength(200);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasIndex(r => r.Code).IsUnique();
        builder.HasIndex(r => new { r.Modality, r.IsActive });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

/// <summary>
/// The dosing meaning of a frequency catalogue item (HIS-105). Separate from
/// <see cref="ClinicalCatalogItemConfiguration"/> because the catalogue row is generic and shared by
/// every clinical coded list; see <see cref="FrequencyDefinition"/> for why.
/// </summary>
public sealed class FrequencyDefinitionConfiguration : IEntityTypeConfiguration<FrequencyDefinition>
{
    public void Configure(EntityTypeBuilder<FrequencyDefinition> builder)
    {
        builder.ToTable("FrequencyDefinitions", "emr");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.ClinicalCatalogItemId).IsRequired();
        builder.Property(f => f.AdministrationsPerCycle).IsRequired();
        builder.Property(f => f.CycleHours).IsRequired();
        builder.Property(f => f.IsAsNeeded).IsRequired();

        builder.Property(f => f.CreatedAt).IsRequired();
        builder.Property(f => f.RowVersion).IsConcurrencyToken();

        // Computed from the stored columns; nothing to persist.
        builder.Ignore(f => f.AdministrationsPerDay);
        builder.Ignore(f => f.IntervalHours);

        builder.HasOne(f => f.CatalogItem).WithMany()
            .HasForeignKey(f => f.ClinicalCatalogItemId).OnDelete(DeleteBehavior.Cascade);

        // One definition per item: two would make "what does BID mean" a question with two answers.
        builder.HasIndex(f => f.ClinicalCatalogItemId).IsUnique();
        builder.HasIndex(f => f.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
