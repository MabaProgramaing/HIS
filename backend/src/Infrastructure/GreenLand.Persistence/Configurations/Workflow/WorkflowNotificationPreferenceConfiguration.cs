using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowNotificationPreferenceConfiguration : IEntityTypeConfiguration<WorkflowNotificationPreference>
{
    public void Configure(EntityTypeBuilder<WorkflowNotificationPreference> builder)
    {
        builder.ToTable("WorkflowNotificationPreferences", "workflow");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.UserId).IsRequired();
        builder.Property(p => p.Category).IsRequired().HasMaxLength(50);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.UserId, p.Category }).IsUnique();
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
