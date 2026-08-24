using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PayrollJournalLineConfiguration : IEntityTypeConfiguration<PayrollJournalLine>
{
    public void Configure(EntityTypeBuilder<PayrollJournalLine> builder)
    {
        builder.ToTable("PayrollJournalLines", "hr");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.AccountCode).HasMaxLength(50).IsRequired();
        builder.Property(l => l.AccountName).HasMaxLength(200).IsRequired();
        builder.Property(l => l.DebitAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(l => l.CreditAmount).HasPrecision(18, 2).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<PayrollJournalEntry>().WithMany().HasForeignKey(l => l.PayrollJournalEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PayrollComponent>().WithMany().HasForeignKey(l => l.PayrollComponentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.PayrollJournalEntryId);
        builder.HasIndex(l => l.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
