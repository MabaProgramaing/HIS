using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkflowDefinitionConfiguration : IEntityTypeConfiguration<WorkflowDefinition>
{
    public void Configure(EntityTypeBuilder<WorkflowDefinition> builder)
    {
        builder.ToTable("WorkflowDefinitions", "hr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Key).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Name).HasMaxLength(256).IsRequired();
        builder.Property(d => d.Description).HasMaxLength(2000);
        builder.Property(d => d.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(d => d.IsActive).IsRequired();

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        // The public Steps property is a computed convenience (a freshly-sorted copy of _steps), not
        // itself a mapped navigation -- without this, EF's convention discovery sees both members as
        // candidates for the same backing field and throws. The real, field-only navigation mutation
        // handlers load via `dbContext.WorkflowDefinitions.Include("_steps")` -- the generic
        // IGenericRepository.GetByIdAsync() does not eager-load it (see AddWorkflowStepCommandHandler).
        builder.Ignore(d => d.Steps);

        builder.HasMany<WorkflowStepDefinition>("_steps")
            .WithOne()
            .HasForeignKey(s => s.WorkflowDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation("_steps").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(d => d.Key);

        // At most one ACTIVE, non-deleted definition per Key -- the DB-level backstop for the same
        // invariant ActivateWorkflowDefinitionCommandHandler checks explicitly (it needs a friendly
        // Result.Failure before this constraint would ever fire).
        builder.HasIndex(d => d.Key).IsUnique().HasFilter("\"IsActive\" = true AND \"IsDeleted\" = false");

        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
