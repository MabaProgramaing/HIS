using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PeriodClosingChecklistConfiguration : IEntityTypeConfiguration<PeriodClosingChecklist>
{
    public void Configure(EntityTypeBuilder<PeriodClosingChecklist> builder)
    {
        builder.ToTable("PeriodClosingChecklists", "billing");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<FiscalPeriod>().WithMany().HasForeignKey(c => c.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.FiscalPeriodId).IsUnique();

        builder.HasMany(c => c.Items)
            .WithOne()
            .HasForeignKey(i => i.PeriodClosingChecklistId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(c => c.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(c => c.IsFullyComplete);
    }
}
