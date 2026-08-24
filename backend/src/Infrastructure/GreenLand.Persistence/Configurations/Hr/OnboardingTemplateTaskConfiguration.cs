using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OnboardingTemplateTaskConfiguration : IEntityTypeConfiguration<OnboardingTemplateTask>
{
    public void Configure(EntityTypeBuilder<OnboardingTemplateTask> builder)
    {
        builder.ToTable("OnboardingTemplateTasks", "hr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.TaskName).HasMaxLength(256).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(2000);
        builder.Property(t => t.OwnerRole).HasMaxLength(128).IsRequired();
        builder.Property(t => t.RequiredEvidence).HasMaxLength(512);
        builder.Property(t => t.DueDaysFromStart).IsRequired();
        builder.Property(t => t.IsMandatory).IsRequired();
        builder.Property(t => t.Sequence).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<OnboardingTemplate>().WithMany().HasForeignKey(t => t.TemplateId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.TemplateId);
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
