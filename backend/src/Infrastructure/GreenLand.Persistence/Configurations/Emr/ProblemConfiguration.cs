using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ProblemConfiguration : IEntityTypeConfiguration<Problem>
{
    public void Configure(EntityTypeBuilder<Problem> builder)
    {
        builder.ToTable("Problems", "emr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.PatientId).IsRequired();
        builder.Property(p => p.EncounterId);
        builder.Property(p => p.Description).HasMaxLength(500).IsRequired();

        builder.OwnsOne(p => p.Code, code =>
        {
            code.Property(c => c.System).HasColumnName("CodeSystem").HasMaxLength(200);
            code.Property(c => c.Code).HasColumnName("Code").HasMaxLength(64);
            code.Property(c => c.Display).HasColumnName("CodeDisplay").HasMaxLength(300);
            code.Property(c => c.SystemVersion).HasColumnName("CodeSystemVersion").HasMaxLength(32);
        });

        builder.Property(p => p.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.Chronicity).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.Certainty).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.OnsetDate);
        builder.Property(p => p.ResolvedDate);
        builder.Property(p => p.Notes).HasMaxLength(2000);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(p => p.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Encounter>()
            .WithMany()
            .HasForeignKey(p => p.EncounterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<DiagnosisDefinition>().WithMany()
            .HasForeignKey(x => x.DiagnosisDefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.PatientId, p.Status });
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
