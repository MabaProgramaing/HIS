using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BankReconciliationConfiguration : IEntityTypeConfiguration<BankReconciliation>
{
    public void Configure(EntityTypeBuilder<BankReconciliation> builder)
    {
        builder.ToTable("BankReconciliations", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.StatementDate).IsRequired();
        builder.Property(r => r.StatementEndingBalance).HasPrecision(18, 4).IsRequired();
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<BankAccount>().WithMany().HasForeignKey(r => r.BankAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.StatementLines)
            .WithOne()
            .HasForeignKey(l => l.BankReconciliationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(r => r.StatementLines)
            .HasField("_statementLines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
