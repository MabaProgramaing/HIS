using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class NumberingSequenceConfiguration : IEntityTypeConfiguration<NumberingSequence>
{
    public void Configure(EntityTypeBuilder<NumberingSequence> builder)
    {
        // Named BillingNumberingSequences, not NumberingSequences, to avoid the exact SQLite-test-
        // fixture table-name collision BillingCostCenters already avoids for the same reason:
        // Postgres schemas keep "billing"."NumberingSequences" and "hr"."NumberingSequences" apart,
        // but SQLite (used only by the test fixture) has no real per-schema table namespace.
        builder.ToTable("BillingNumberingSequences", "billing");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.YearLabel).HasMaxLength(16).IsRequired();
        builder.Property(s => s.Prefix).HasMaxLength(16).IsRequired();
        builder.Property(s => s.NextValue).IsRequired();
        builder.Property(s => s.Padding).IsRequired();
        builder.Property(s => s.IsActive).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<FiscalYear>().WithMany().HasForeignKey(s => s.FiscalYearId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.DocumentType, s.FiscalYearId }).IsUnique();
    }
}
