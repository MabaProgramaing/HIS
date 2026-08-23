using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class MfaRecoveryCodeConfiguration : IEntityTypeConfiguration<MfaRecoveryCode>
{
    public void Configure(EntityTypeBuilder<MfaRecoveryCode> builder)
    {
        builder.ToTable("MfaRecoveryCodes", "shared");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.CodeHash).HasMaxLength(128).IsRequired();

        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasIndex(c => c.AppUserId);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
