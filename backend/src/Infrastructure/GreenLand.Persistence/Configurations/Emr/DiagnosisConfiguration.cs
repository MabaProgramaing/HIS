using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class DiagnosisConfiguration : IEntityTypeConfiguration<Diagnosis>
{
    public void Configure(EntityTypeBuilder<Diagnosis> builder)
    {
        builder.ToTable("Diagnoses", "emr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.PatientId).IsRequired();
        builder.Property(d => d.EncounterId).IsRequired();
        builder.Property(d => d.ProblemId);

        builder.OwnsOne(d => d.Code, code =>
        {
            code.Property(c => c.System).HasColumnName("CodeSystem").HasMaxLength(200).IsRequired();
            code.Property(c => c.Code).HasColumnName("Code").HasMaxLength(64).IsRequired();
            code.Property(c => c.Display).HasColumnName("CodeDisplay").HasMaxLength(300).IsRequired();
            code.Property(c => c.SystemVersion).HasColumnName("CodeSystemVersion").HasMaxLength(32);
        });

        builder.Property(d => d.ClinicalText).HasMaxLength(1000).IsRequired();
        builder.Property(d => d.DiagnosisType).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(d => d.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(d => d.DiagnosedAt).IsRequired();

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(d => d.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Encounter>()
            .WithMany()
            .HasForeignKey(d => d.EncounterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Problem>()
            .WithMany()
            .HasForeignKey(d => d.ProblemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(d => d.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<DiagnosisDefinition>().WithMany()
            .HasForeignKey(x => x.DiagnosisDefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.PatientId, d.DiagnosedAt });
        builder.HasIndex(d => d.EncounterId);
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
