using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class ChequeConfiguration : IEntityTypeConfiguration<Cheque>
{
    public void Configure(EntityTypeBuilder<Cheque> builder)
    {
        builder.ToTable("Cheques", "billing");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Number).HasMaxLength(64).IsRequired();
        builder.Property(c => c.ChequeNumber).HasMaxLength(64).IsRequired();
        builder.Property(c => c.Direction).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.CounterpartyName).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.IssueDate).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(1000);
        builder.Property(c => c.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<BankAccount>().WithMany().HasForeignKey(c => c.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(c => c.OffsetAccountId).OnDelete(DeleteBehavior.Restrict);

        // JournalEntryId/ReversalJournalEntryId are deliberately plain columns, not FK relationships
        // -- two separate references to the same target type with no navigation property, the same
        // choice JournalEntry's own ReversedByJournalEntryId/ReversalOfJournalEntryId already made.
        builder.HasIndex(c => c.Number).IsUnique();
        builder.HasIndex(c => new { c.BankAccountId, c.Direction, c.Status });
    }
}
