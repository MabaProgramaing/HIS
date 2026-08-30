using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PayrollJournalEntryConfiguration : IEntityTypeConfiguration<PayrollJournalEntry>
{
    public void Configure(EntityTypeBuilder<PayrollJournalEntry> builder)
    {
        builder.ToTable("PayrollJournalEntries", "hr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.BatchNumber).HasMaxLength(40).IsRequired();
        builder.Property(e => e.Checksum).HasMaxLength(64).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.PostedAt).IsRequired();

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<PayrollRun>().WithMany().HasForeignKey(e => e.PayrollRunId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.PayrollRunId).IsUnique();
        builder.HasIndex(e => e.BatchNumber).IsUnique();
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
