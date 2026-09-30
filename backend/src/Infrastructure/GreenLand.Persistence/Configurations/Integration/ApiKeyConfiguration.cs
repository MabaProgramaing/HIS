using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Integration;

public sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable("ApiKeys", "integration");

        builder.HasKey(k => k.Id);

        builder.Property(k => k.KeyPrefix).HasMaxLength(32).IsRequired();
        builder.Property(k => k.KeyHash).HasMaxLength(128).IsRequired();
        builder.Property(k => k.Label).HasMaxLength(100);
        builder.Property(k => k.IssuedAt).IsRequired();
        builder.Property(k => k.RevokedBy).HasMaxLength(256);
        builder.Property(k => k.RevokedReason).HasMaxLength(500);
        builder.Ignore(k => k.IsRevoked);

        builder.Property(k => k.CreatedAt).IsRequired();
        builder.Property(k => k.RowVersion).IsConcurrencyToken();

        // Authentication looks a key up by its prefix on every request.
        builder.HasIndex(k => k.KeyPrefix).IsUnique();
        builder.HasIndex(k => k.ClientApplicationId);

        builder.HasOne<ClientApplication>().WithMany().HasForeignKey(k => k.ClientApplicationId).OnDelete(DeleteBehavior.Restrict);
    }
}
