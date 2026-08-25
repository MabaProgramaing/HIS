using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs", "shared");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.UserName).HasMaxLength(64);
        builder.Property(l => l.Action).HasMaxLength(200).IsRequired();
        builder.Property(l => l.EntityName).HasMaxLength(100);
        builder.Property(l => l.EntityId).HasMaxLength(64);
        builder.Property(l => l.Summary).HasMaxLength(1000).IsRequired();
        builder.Property(l => l.OldValueJson).HasColumnType("jsonb");
        builder.Property(l => l.NewValueJson).HasColumnType("jsonb");

        builder.HasIndex(l => l.OccurredAtUtc);
        builder.HasIndex(l => l.UserId);
        builder.HasIndex(l => l.EntityName);
        builder.HasIndex(l => l.Action);
    }
}
