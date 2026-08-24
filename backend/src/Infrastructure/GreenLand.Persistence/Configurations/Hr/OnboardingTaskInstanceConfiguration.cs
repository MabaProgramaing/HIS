using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OnboardingTaskInstanceConfiguration : IEntityTypeConfiguration<OnboardingTaskInstance>
{
    public void Configure(EntityTypeBuilder<OnboardingTaskInstance> builder)
    {
        builder.ToTable("OnboardingTaskInstances", "hr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.TaskName).HasMaxLength(256).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(2000);
        builder.Property(t => t.OwnerRole).HasMaxLength(128).IsRequired();
        builder.Property(t => t.RequiredEvidence).HasMaxLength(512);
        builder.Property(t => t.DueDate).IsRequired();
        builder.Property(t => t.IsMandatory).IsRequired();
        builder.Property(t => t.Sequence).IsRequired();
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.CompletedBy).HasMaxLength(256);
        builder.Property(t => t.EvidenceNote).HasMaxLength(2000);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<OnboardingInstance>().WithMany().HasForeignKey(t => t.InstanceId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.InstanceId);
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
