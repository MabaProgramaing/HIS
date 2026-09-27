using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CustomerCreditNoteConfiguration : IEntityTypeConfiguration<CustomerCreditNote>
{
    public void Configure(EntityTypeBuilder<CustomerCreditNote> builder)
    {
        builder.ToTable("CustomerCreditNotes", "billing");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Number).HasMaxLength(64).IsRequired();
        builder.Property(n => n.CreditNoteDate).IsRequired();
        builder.Property(n => n.Description).HasMaxLength(1000);
        builder.Property(n => n.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(n => n.TaxAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(n => n.BaseAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(n => n.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.Property(n => n.CreatedAt).IsRequired();
        builder.Property(n => n.RowVersion).IsConcurrencyToken();

        builder.HasOne<Customer>().WithMany().HasForeignKey(n => n.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesInvoice>().WithMany().HasForeignKey(n => n.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(n => n.JournalEntryId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(n => n.Number).IsUnique();
        builder.HasIndex(n => n.SalesInvoiceId);
    }
}
