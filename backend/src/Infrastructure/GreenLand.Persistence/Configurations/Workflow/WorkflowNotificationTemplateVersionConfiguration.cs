using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowNotificationTemplateVersionConfiguration : IEntityTypeConfiguration<WorkflowNotificationTemplateVersion>
{
    public void Configure(EntityTypeBuilder<WorkflowNotificationTemplateVersion> builder)
    {
        builder.ToTable("WorkflowNotificationTemplateVersions", "workflow");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.TemplateId).IsRequired();
        builder.Property(v => v.VersionNumber).IsRequired();
        builder.Property(v => v.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(v => v.Subject).IsRequired().HasMaxLength(300);
        builder.Property(v => v.Body).IsRequired().HasMaxLength(4000);
        builder.Property(v => v.AllowedVariablesCsv).IsRequired().HasMaxLength(1000);

        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowNotificationTemplate>().WithMany()
            .HasForeignKey(v => v.TemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(v => v.PublishedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(v => new { v.TemplateId, v.VersionNumber }).IsUnique();
        builder.HasIndex(v => v.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
