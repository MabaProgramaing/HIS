using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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

        builder.Property(u => u.FailedLoginAttempts).IsRequired();
        builder.Property(u => u.LockedUntil);

        builder.Property(u => u.ModuleAccess)
            .HasField("_moduleAccess")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("ModuleAccess")
            .HasConversion(
                v => string.Join(',', v),
                v => string.IsNullOrEmpty(v) ? new List<string>() : v.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                new ValueComparer<IReadOnlyCollection<string>>(
                    (a, b) => (a ?? Array.Empty<string>()).SequenceEqual(b ?? Array.Empty<string>()),
                    v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
                    v => v.ToList()));

        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.RowVersion).IsConcurrencyToken();

        builder.HasIndex(u => u.Username).IsUnique();
        builder.HasIndex(u => u.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
