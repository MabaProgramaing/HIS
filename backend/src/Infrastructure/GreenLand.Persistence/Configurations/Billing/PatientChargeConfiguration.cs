using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PatientChargeConfiguration : IEntityTypeConfiguration<PatientCharge>
{
    public void Configure(EntityTypeBuilder<PatientCharge> builder)
    {
        builder.ToTable("PatientCharges", "billing");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.SourceType).HasMaxLength(64).IsRequired();
        builder.Property(c => c.OriginalQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.CreditDueQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.CreditedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(16).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        // Patient and encounter belong to the EMR module; they are held as plain ids so billing carries no foreign
        // key into clinical tables.
        builder.HasOne<Item>().WithMany().HasForeignKey(c => c.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesInvoice>().WithMany().HasForeignKey(c => c.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CustomerCreditNote>().WithMany().HasForeignKey(c => c.CreditNoteId).OnDelete(DeleteBehavior.Restrict);

        // One charge per clinical source line, however many times its event is delivered.
        builder.HasIndex(c => new { c.SourceType, c.SourceId }).IsUnique();
        builder.HasIndex(c => new { c.PatientId, c.Status });
        builder.HasIndex(c => c.EncounterId);
        builder.HasIndex(c => c.SalesInvoiceId);
    }
}
