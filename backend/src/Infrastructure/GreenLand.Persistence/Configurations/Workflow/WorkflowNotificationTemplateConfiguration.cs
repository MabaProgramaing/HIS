using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowNotificationTemplateConfiguration : IEntityTypeConfiguration<WorkflowNotificationTemplate>
{
    public void Configure(EntityTypeBuilder<WorkflowNotificationTemplate> builder)
    {
        builder.ToTable("WorkflowNotificationTemplates", "workflow");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Code).IsRequired().HasMaxLength(100);
        builder.Property(t => t.Channel).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.Locale).IsRequired().HasMaxLength(8);
        builder.Property(t => t.Description).HasMaxLength(500);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasIndex(t => new { t.Code, t.Channel, t.Locale }).IsUnique();
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
