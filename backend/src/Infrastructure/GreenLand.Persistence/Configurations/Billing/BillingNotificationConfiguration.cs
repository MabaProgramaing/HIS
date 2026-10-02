using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BillingNotificationConfiguration : IEntityTypeConfiguration<BillingNotification>
{
    public void Configure(EntityTypeBuilder<BillingNotification> builder)
    {
        builder.ToTable("BillingNotifications", "billing");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Channel).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(n => n.AlertType).HasMaxLength(64).IsRequired();
        builder.Property(n => n.Severity).HasMaxLength(16).IsRequired();
        builder.Property(n => n.Title).HasMaxLength(200).IsRequired();
        builder.Property(n => n.Body).HasMaxLength(2000).IsRequired();
        builder.Property(n => n.DedupeKey).HasMaxLength(96).IsRequired();
        builder.Property(n => n.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(n => n.StatusDetail).HasMaxLength(500);
        builder.Ignore(n => n.IsRead);

        builder.Property(n => n.CreatedAt).IsRequired();
        builder.Property(n => n.RowVersion).IsConcurrencyToken();

        // A person is told about the same alert once a day per channel; the engine checks, this stops a race.
        builder.HasIndex(n => new { n.AppUserId, n.Channel, n.DedupeKey }).IsUnique();
        builder.HasIndex(n => new { n.AppUserId, n.Channel, n.ReadAt });
    }
}

public sealed class BillingNotificationPreferenceConfiguration : IEntityTypeConfiguration<BillingNotificationPreference>
{
    public void Configure(EntityTypeBuilder<BillingNotificationPreference> builder)
    {
        builder.ToTable("BillingNotificationPreferences", "billing");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.AlertType).HasMaxLength(64).IsRequired();
        builder.Property(p => p.Channel).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(p => p.IsEnabled).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => new { p.AppUserId, p.AlertType, p.Channel }).IsUnique();
    }
}

public sealed class BillingNotificationProfileConfiguration : IEntityTypeConfiguration<BillingNotificationProfile>
{
    public void Configure(EntityTypeBuilder<BillingNotificationProfile> builder)
    {
        builder.ToTable("BillingNotificationProfiles", "billing");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Language).HasMaxLength(8).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => p.AppUserId).IsUnique();
    }
}
