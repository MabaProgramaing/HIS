using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Integration;

public sealed class IntegrationAuditEntryConfiguration : IEntityTypeConfiguration<IntegrationAuditEntry>
{
    public void Configure(EntityTypeBuilder<IntegrationAuditEntry> builder)
    {
        builder.ToTable("IntegrationAuditEntries", "integration");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Event).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.Detail).HasMaxLength(1000).IsRequired();
        builder.Property(e => e.Actor).HasMaxLength(256);
        builder.Property(e => e.IpAddress).HasMaxLength(64);
        builder.Property(e => e.OccurredAt).IsRequired();

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasIndex(e => new { e.ClientApplicationId, e.OccurredAt });
    }
}
