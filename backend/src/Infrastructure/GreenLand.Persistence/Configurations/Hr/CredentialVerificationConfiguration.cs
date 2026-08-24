using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CredentialVerificationConfiguration : IEntityTypeConfiguration<CredentialVerification>
{
    public void Configure(EntityTypeBuilder<CredentialVerification> builder)
    {
        builder.ToTable("CredentialVerifications", "hr");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(v => v.RequestedBy).HasMaxLength(256).IsRequired();
        builder.Property(v => v.VerificationMethod).HasMaxLength(200);
        builder.Property(v => v.VerificationSource).HasMaxLength(200);
        builder.Property(v => v.EvidenceNotes).HasMaxLength(2000);

        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.RowVersion).IsConcurrencyToken();

        builder.HasOne<Credential>().WithMany().HasForeignKey(v => v.CredentialId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(v => v.CredentialId);
        builder.HasIndex(v => v.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
