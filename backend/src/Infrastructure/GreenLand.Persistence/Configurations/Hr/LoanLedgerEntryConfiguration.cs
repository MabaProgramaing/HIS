using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class LoanLedgerEntryConfiguration : IEntityTypeConfiguration<LoanLedgerEntry>
{
    public void Configure(EntityTypeBuilder<LoanLedgerEntry> builder)
    {
        builder.ToTable("LoanLedgerEntries", "hr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.EntryType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.EffectiveDate).IsRequired();
        builder.Property(e => e.ReferenceType).HasMaxLength(50);
        builder.Property(e => e.Notes).HasMaxLength(1000);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EmployeeLoan>().WithMany().HasForeignKey(e => e.LoanId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.LoanId);
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
