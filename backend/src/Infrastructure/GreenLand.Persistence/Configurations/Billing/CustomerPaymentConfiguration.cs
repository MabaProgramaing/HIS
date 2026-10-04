using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CustomerPaymentConfiguration : IEntityTypeConfiguration<CustomerPayment>
{
    public void Configure(EntityTypeBuilder<CustomerPayment> builder)
    {
        builder.ToTable("CustomerPayments", "billing");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Number).HasMaxLength(64).IsRequired();
        builder.Property(p => p.PaymentDate).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(1000);
        builder.Property(p => p.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(p => p.UnappliedAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(p => p.CurrencyCode).HasMaxLength(3);
        builder.HasOne<Company>().WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(p => p.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.BranchId);
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.ExchangeRate).HasPrecision(18, 8).IsRequired().HasDefaultValue(1m);
        builder.Property(p => p.ExchangeRateSource).HasConversion<string>().HasMaxLength(32);
        builder.Property(p => p.RealizedExchangeDifference).HasPrecision(18, 4).IsRequired();
        builder.Property(p => p.CashRoundingDifference).HasPrecision(18, 4).IsRequired();
        builder.Property(p => p.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Customer>().WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(p => p.CashAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(p => p.AdvanceAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(p => p.JournalEntryId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(p => p.PaymentReference).HasMaxLength(64);
        builder.Property(p => p.PaymentReferenceKey).HasMaxLength(64);

        builder.HasIndex(p => p.Number).IsUnique();

        // The same external reference cannot be recorded twice for the same customer (spec §102). A cancelled
        // payment has been undone, so its reference is free to reuse.
        builder.HasIndex(p => new { p.CustomerId, p.PaymentReferenceKey })
            .IsUnique()
            .HasFilter("\"PaymentReferenceKey\" IS NOT NULL AND \"Status\" <> 'Cancelled'");

        builder.HasMany(p => p.Allocations)
            .WithOne()
            .HasForeignKey(a => a.CustomerPaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(p => p.Allocations)
            .HasField("_allocations")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(p => p.CreditApplications)
            .WithOne()
            .HasForeignKey(a => a.CustomerPaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(p => p.CreditApplications)
            .HasField("_creditApplications")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(p => p.Refunds)
            .WithOne()
            .HasForeignKey(r => r.CustomerPaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(p => p.Refunds)
            .HasField("_refunds")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
