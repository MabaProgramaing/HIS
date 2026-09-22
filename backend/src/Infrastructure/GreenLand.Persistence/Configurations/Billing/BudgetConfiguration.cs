using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> builder)
    {
        builder.ToTable("Budgets", "billing");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.Code).HasMaxLength(32).IsRequired();
        builder.Property(b => b.Name).HasMaxLength(200).IsRequired();
        builder.Property(b => b.Version).HasConversion<string>().HasMaxLength(32).IsRequired();

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasOne<FiscalYear>().WithMany().HasForeignKey(b => b.FiscalYearId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => b.Code).IsUnique();
        builder.HasIndex(b => b.SourceBudgetId);

        builder.HasOne<Budget>().WithMany().HasForeignKey(b => b.SourceBudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(b => b.LinesAreEditable);

        builder.HasMany(b => b.Lines)
            .WithOne()
            .HasForeignKey(l => l.BudgetId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(b => b.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
