using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> builder)
    {
        builder.ToTable("JournalEntries", "billing");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Number).HasMaxLength(64).IsRequired();
        builder.Property(e => e.EntryDate).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(1000);
        builder.Property(e => e.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.SourceType).HasMaxLength(100);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasIndex(e => e.Number).IsUnique();
        builder.HasIndex(e => e.FiscalPeriodId);
        // UNIQUE, and filtered (HIS-223). The source reference is how a system-derived entry says which
        // event produced it, and InventoryCostToJournalHandler passes the outbox EventId as SourceId --
        // so it is an idempotency key that was carried, stored and indexed for lookup while nothing
        // enforced it. The handler commits the entry in one transaction and marks the inbox row in a
        // separate save (its own doc comment explains why that seam is necessary), so a crash between the
        // two left the posting made and the message unmarked, and a re-drive posted the same inventory
        // cost to a hospital general ledger twice. An index without IsUnique made that DETECTABLE and not
        // PREVENTED, which is the worst of the three states because the index makes it look handled.
        //
        // The filter has two clauses and BOTH are load-bearing.
        //
        // SourceType IS NOT NULL, spelled out rather than leaning on NULL semantics. PostgreSQL does
        // permit repeated NULLs in a unique index, so IsUnique() alone would happen to work -- but a
        // hand-written entry leaves both columns null, and "any number of manual entries are allowed
        // because of how this provider treats NULL" is a rule nobody can read off the line.
        //
        // ReversalOfJournalEntryId IS NULL, because A REVERSAL DELIBERATELY REUSES THE ORIGINAL'S SOURCE
        // REFERENCE. CreateReversal copies original.SourceType and original.SourceId (spec §158: the
        // reversing entry has to be traceable to the same business document), so an original and its
        // reversal legitimately share the pair. Without this clause the constraint breaks cancelling a
        // supplier payment, a customer payment, a credit note and a debit note -- which is not a
        // hypothetical: those four handlers have tests, and they are what caught it.
        //
        // So what is unique is "at most one ORIGINAL posting per source", which is the rule that actually
        // stops a double post. Reversals are counted by their own ReversalOfJournalEntryId, and an entry
        // can be reversed once because ReversedByJournalEntryId is set on the original.
        //
        // SCOPED TO THE INVENTORY SOURCE, because that is the only source reference that is an idempotency
        // key. Everywhere else the reference names the business DOCUMENT a posting is about, and a document
        // is legitimately posted against more than once: a second partial payment on the same invoice
        // (CustomerPayment -> SalesInvoiceId), a second credit note against it (CustomerCreditNote ->
        // invoice), a second partial refund of a payment, every generation of a recurring journal
        // (RecurringJournal -> template). Unscoped, each of those was refused by this index -- the first
        // installment posted and the second threw. "inventory" is InventoryPostingSource.SourceType; it is
        // spelled here because Persistence does not reference the Application layer.
        builder.HasIndex(e => new { e.SourceType, e.SourceId })
            .IsUnique()
            .HasFilter("\"SourceType\" = 'inventory' AND \"ReversalOfJournalEntryId\" IS NULL");

        builder.HasMany(e => e.Lines)
            .WithOne()
            .HasForeignKey(l => l.JournalEntryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(e => e.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
