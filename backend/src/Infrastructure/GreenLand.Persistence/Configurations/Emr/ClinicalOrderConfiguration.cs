using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ClinicalOrderConfiguration : IEntityTypeConfiguration<ClinicalOrder>
{
    public void Configure(EntityTypeBuilder<ClinicalOrder> builder)
    {
        builder.ToTable("ClinicalOrders", "emr");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.PatientId).IsRequired();
        builder.Property(o => o.EncounterId).IsRequired();
        builder.Property(o => o.OrderType).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(o => o.Priority).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(o => o.OrderingProviderId).IsRequired();
        builder.Property(o => o.OrderedAt).IsRequired();
        builder.Property(o => o.RequestedAt);
        builder.Property(o => o.ClinicalIndication).HasMaxLength(1000).IsRequired();
        builder.Property(o => o.Instructions).HasMaxLength(2000);
        builder.Property(o => o.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(o => o.CancellationReason).HasMaxLength(1000);
        builder.Property(o => o.RelatedDiagnosisId);

        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(o => o.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(o => o.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(o => o.OrderingProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Diagnosis>().WithMany().HasForeignKey(o => o.RelatedDiagnosisId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.OrderableName).HasMaxLength(300);
        builder.HasOne<LabTestDefinition>().WithMany()
            .HasForeignKey(x => x.LabTestDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RadiologyStudyDefinition>().WithMany()
            .HasForeignKey(x => x.RadiologyStudyDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProcedureDefinition>().WithMany()
            .HasForeignKey(x => x.ProcedureDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.CancellationReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(o => new { o.PatientId, o.Status });
        builder.HasIndex(o => o.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
