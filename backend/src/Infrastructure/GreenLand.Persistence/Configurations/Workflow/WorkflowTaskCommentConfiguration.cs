using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowTaskCommentConfiguration : IEntityTypeConfiguration<WorkflowTaskComment>
{
    public void Configure(EntityTypeBuilder<WorkflowTaskComment> builder)
    {
        builder.ToTable("WorkflowTaskComments", "workflow");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.WorkflowTaskId).IsRequired();
        builder.Property(c => c.WorkflowInstanceId).IsRequired();
        builder.Property(c => c.Text).IsRequired().HasMaxLength(2000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowTask>().WithMany()
            .HasForeignKey(c => c.WorkflowTaskId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowInstance>().WithMany()
            .HasForeignKey(c => c.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.WorkflowTaskId);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
