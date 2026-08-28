using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BankStatementLineConfiguration : IEntityTypeConfiguration<BankStatementLine>
{
    public void Configure(EntityTypeBuilder<BankStatementLine> builder)
    {
        builder.ToTable("BankStatementLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.TransactionDate).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(1000);
        builder.Property(l => l.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.ReferenceNumber).HasMaxLength(64);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<BankTransaction>().WithMany().HasForeignKey(l => l.MatchedBankTransactionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.MatchedBankTransactionId).IsUnique().HasFilter("\"MatchedBankTransactionId\" IS NOT NULL");
    }
}
