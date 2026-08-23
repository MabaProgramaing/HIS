using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class WebAuthnCredentialConfiguration : IEntityTypeConfiguration<WebAuthnCredential>
{
    public void Configure(EntityTypeBuilder<WebAuthnCredential> builder)
    {
        builder.ToTable("WebAuthnCredentials", "shared");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.CredentialId).IsRequired();
        builder.Property(c => c.PublicKey).IsRequired();
        builder.Property(c => c.Nickname).HasMaxLength(128).IsRequired();

        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasIndex(c => c.AppUserId);
        builder.HasIndex(c => c.CredentialId).IsUnique();
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
