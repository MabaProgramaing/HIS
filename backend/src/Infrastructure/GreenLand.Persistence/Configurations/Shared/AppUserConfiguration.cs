using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("AppUsers", "shared");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Username)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(u => u.PasswordHash)
            .IsRequired();

        builder.OwnsOne(u => u.Name, name =>
        {
            name.Property(n => n.FirstName).HasColumnName("FirstName").HasMaxLength(100).IsRequired();
            name.Property(n => n.LastName).HasColumnName("LastName").HasMaxLength(100).IsRequired();
            name.Property(n => n.MiddleName).HasColumnName("MiddleName").HasMaxLength(100);
        });

        builder.OwnsOne(u => u.ContactInfo, contact =>
        {
            contact.Property(c => c.Email).HasColumnName("Email").HasMaxLength(256).IsRequired();
            contact.Property(c => c.PhoneNumber).HasColumnName("PhoneNumber").HasMaxLength(32);
            contact.HasIndex(c => c.Email).IsUnique();
        });

        builder.Property(u => u.IsActive).IsRequired();

        // Two-letter codes today (en, ar); 16 leaves room for a regional tag like "ar-sa" without a
        // migration if the template surface ever grows one. Null means no preference (HIS-230).
        builder.Property(u => u.PreferredLanguage).HasMaxLength(16);

        builder.Property(u => u.FailedLoginAttempts).IsRequired();
        builder.Property(u => u.LockedUntil);

        builder.Property(u => u.TotpSecret).HasMaxLength(64);
        builder.Property(u => u.IsMfaEnabled).IsRequired();
        builder.Property(u => u.MfaEnabledAt);

        builder.HasMany(u => u.Roles)
            .WithMany()
            .UsingEntity(j => j.ToTable("AppUserRoles", "shared"));

        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.RowVersion).IsConcurrencyToken();

        builder.HasIndex(u => u.Username).IsUnique();
        builder.HasIndex(u => u.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
