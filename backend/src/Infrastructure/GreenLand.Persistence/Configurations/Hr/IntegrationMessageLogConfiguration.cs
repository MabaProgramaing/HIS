using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class IntegrationMessageLogConfiguration : IEntityTypeConfiguration<IntegrationMessageLog>
{
    public void Configure(EntityTypeBuilder<IntegrationMessageLog> builder)
    {
        builder.ToTable("IntegrationMessageLogs", "hr");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.SourceSystem).HasMaxLength(50).IsRequired();
        builder.Property(m => m.TargetSystem).HasMaxLength(100).IsRequired();
        builder.Property(m => m.EventType).HasMaxLength(100).IsRequired();
        builder.Property(m => m.Payload).IsRequired();
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(m => m.ErrorMessage).HasMaxLength(2000);

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasIndex(m => m.EventType);
        builder.HasIndex(m => m.Status);
        builder.HasIndex(m => m.CorrelationId);
        builder.HasIndex(m => m.OccurredAtUtc);
        builder.HasIndex(m => m.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
