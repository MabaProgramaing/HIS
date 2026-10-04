using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class AccrualConfiguration : IEntityTypeConfiguration<Accrual>
{
    public void Configure(EntityTypeBuilder<Accrual> builder)
    {
        builder.ToTable("Accruals", "billing");

        builder.HasKey(a => a.Id);
        builder.HasOne<Company>().WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.CompanyId);

        builder.Property(a => a.Number).HasMaxLength(64).IsRequired();
        builder.Property(a => a.Type).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(a => a.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(a => a.EntryDate).IsRequired();
        builder.Property(a => a.Description).HasMaxLength(1000);
        builder.Property(a => a.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(a => a.AccrualAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(a => a.RecognitionAccountId).OnDelete(DeleteBehavior.Restrict);

        // JournalEntryId/ReversalJournalEntryId are deliberately plain columns, not FK relationships
        // -- the same choice Cheque's own JournalEntryId/ReversalJournalEntryId already made.
        builder.HasIndex(a => a.Number).IsUnique();
    }
}
