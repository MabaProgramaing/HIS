using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PeriodClosingChecklistItemConfiguration : IEntityTypeConfiguration<PeriodClosingChecklistItem>
{
    public void Configure(EntityTypeBuilder<PeriodClosingChecklistItem> builder)
    {
        builder.ToTable("PeriodClosingChecklistItems", "billing");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.TaskType).IsRequired();
        builder.Property(i => i.SortOrder).IsRequired();
        builder.Property(i => i.IsCompleted).IsRequired();
        builder.Property(i => i.CompletedBy).HasMaxLength(256);
        builder.Property(i => i.Notes).HasMaxLength(2000);

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.HasIndex(i => new { i.PeriodClosingChecklistId, i.TaskType }).IsUnique();
    }
}
