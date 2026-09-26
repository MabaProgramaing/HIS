using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("AuditEvents", "shared");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.EventType).HasMaxLength(128).IsRequired();
        builder.Property(e => e.ActorUsername).HasMaxLength(64);
        builder.Property(e => e.Result).HasMaxLength(32).IsRequired();
        builder.Property(e => e.IpAddress).HasMaxLength(64);
        builder.Property(e => e.Metadata).HasColumnType("jsonb");
        builder.Property(e => e.EntityType).HasMaxLength(100);
        builder.Property(e => e.Facility).HasMaxLength(300);

        builder.HasIndex(e => e.OccurredAt);
        builder.HasIndex(e => e.EventType);
        builder.HasIndex(e => e.ActorUserId);
        builder.HasIndex(e => e.SubjectUserId);
        builder.HasIndex(e => e.PatientId);

        // Indexed because the question it answers is a lookup, not a scan: "what else happened in
        // this session" is the first thing asked after a suspicious row, and revoking the session is
        // the action that follows (HIS-153).
        builder.HasIndex(e => e.SessionId);
    }
}
