using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class KnowledgeTransferTaskConfiguration : IEntityTypeConfiguration<KnowledgeTransferTask>
{
    public void Configure(EntityTypeBuilder<KnowledgeTransferTask> builder)
    {
        builder.ToTable("KnowledgeTransferTasks", "hr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Description).HasMaxLength(2000).IsRequired();
        builder.Property(t => t.DueDate).IsRequired();
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<OffboardingCase>().WithMany().HasForeignKey(t => t.OffboardingCaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(t => t.SuccessorEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.OffboardingCaseId);
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
