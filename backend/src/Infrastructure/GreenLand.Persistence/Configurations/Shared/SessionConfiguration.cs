using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("Sessions", "shared");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.InitialClientIp).HasMaxLength(64);
        builder.Property(s => s.LastClientIp).HasMaxLength(64);
        builder.Property(s => s.InitialUserAgent).HasMaxLength(512);
        builder.Property(s => s.Browser).HasMaxLength(64);
        builder.Property(s => s.BrowserVersion).HasMaxLength(32);
        builder.Property(s => s.OperatingSystem).HasMaxLength(64);
        builder.Property(s => s.OperatingSystemVersion).HasMaxLength(32);
        builder.Property(s => s.RevocationReason).HasMaxLength(256);
        builder.Property(s => s.AuthenticationMethod).HasMaxLength(32).IsRequired();

        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasIndex(s => s.AppUserId);
        builder.HasIndex(s => new { s.AppUserId, s.Status });
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");

        // RefreshToken.FamilyId is a plain Guid column (not a navigation-backed FK on that side,
        // to avoid touching the RefreshToken entity's shape) that always equals a Session.Id --
        // configured from this side as a shadow relationship so the constraint exists in the
        // database without adding a Session navigation property to RefreshToken.
        builder.HasMany<RefreshToken>()
            .WithOne()
            .HasForeignKey(t => t.FamilyId)
            .HasPrincipalKey(s => s.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
