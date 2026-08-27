using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowDelegationConfiguration : IEntityTypeConfiguration<WorkflowDelegation>
{
    public void Configure(EntityTypeBuilder<WorkflowDelegation> builder)
    {
        builder.ToTable("PlatformWorkflowDelegations", "workflow");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.DelegatorId).IsRequired();
        builder.Property(d => d.DelegateId).IsRequired();
        builder.Property(d => d.StartsAt).IsRequired();
        builder.Property(d => d.EndsAt).IsRequired();
        builder.Property(d => d.SourceModule).HasMaxLength(50);
        builder.Property(d => d.Reason).HasMaxLength(1000);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.DelegatorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.DelegateId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.DelegatorId, d.IsRevoked });
        builder.HasIndex(d => d.DelegateId);
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
