using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class FamilyHistoryEntryConfiguration : IEntityTypeConfiguration<FamilyHistoryEntry>
{
    public void Configure(EntityTypeBuilder<FamilyHistoryEntry> builder)
    {
        builder.ToTable("FamilyHistoryEntries", "emr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.PatientId).IsRequired();
        builder.Property(e => e.Relationship).HasMaxLength(100).IsRequired();
        builder.Property(e => e.Condition).HasMaxLength(300).IsRequired();

        builder.OwnsOne(e => e.Code, code =>
        {
            code.Property(c => c.System).HasColumnName("CodeSystem").HasMaxLength(200);
            code.Property(c => c.Code).HasColumnName("Code").HasMaxLength(64);
            code.Property(c => c.Display).HasColumnName("CodeDisplay").HasMaxLength(300);
            code.Property(c => c.SystemVersion).HasColumnName("CodeSystemVersion").HasMaxLength(32);
        });

        builder.Property(e => e.AgeOfOnset);
        builder.Property(e => e.Notes).HasMaxLength(2000);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(e => e.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.RelationshipItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiagnosisDefinition>().WithMany()
            .HasForeignKey(x => x.DiagnosisDefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.PatientId);
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
