using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        // Named BillingSuppliers, not Suppliers, to avoid colliding with Inventory's own
        // "Suppliers" table in the SQLite Application-test fixture, which has no concept of
        // Postgres schemas -- the same collision (and fix) as Billing's CostCenter table.
        builder.ToTable("BillingSuppliers", "billing");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Code).HasMaxLength(32).IsRequired();
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.Property(s => s.Email).HasMaxLength(256);
        builder.Property(s => s.PaymentTermsDays).IsRequired();
        builder.Property(s => s.IsActive).IsRequired();
        builder.Property(s => s.CurrencyCode).HasMaxLength(3);
        builder.Property(s => s.ProcurementStatus).HasConversion<string>().HasMaxLength(32).HasDefaultValue(SupplierProcurementStatus.Approved).IsRequired();
        builder.Property(s => s.ProcurementStatusReason).HasMaxLength(500);
        builder.Property(s => s.PurchaseLimit).HasPrecision(18, 4);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasIndex(s => s.Code).IsUnique();
    }
}
