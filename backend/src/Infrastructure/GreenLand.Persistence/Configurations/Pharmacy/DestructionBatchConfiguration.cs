using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// A batch of non-controlled stock destroyed together (spec §28; HIS-124), and the lines in it.
/// The certificate is an attachment; the legacy free-text reference stays beside it rather than
/// being migrated away, because for a destruction recorded before attachments existed it is the
/// only evidence that destruction has.
/// </summary>
public sealed class DestructionBatchConfiguration : IEntityTypeConfiguration<DestructionBatch>
{
    public void Configure(EntityTypeBuilder<DestructionBatch> builder)
    {
        builder.ToTable("DestructionBatches", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Number).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Method).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.CertificateReference).HasMaxLength(200);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.IsOpen);
        builder.Ignore(x => x.TotalQuantity);
        builder.Ignore(x => x.LineCount);

        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AuthorisedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.WitnessUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.DestroyedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyAttachment>().WithMany().HasForeignKey(x => x.CertificateAttachmentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines).WithOne()
            .HasForeignKey(l => l.DestructionBatchId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.Number).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PharmacyLocationId, x.Status });

        // The waste report's own read: destroyed batches by date.
        builder.HasIndex(x => x.DestroyedAt);
    }
}

public sealed class DestructionBatchLineConfiguration : IEntityTypeConfiguration<DestructionBatchLine>
{
    public void Configure(EntityTypeBuilder<DestructionBatchLine> builder)
    {
        builder.ToTable("DestructionBatchLines", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Reason).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.SourceKey);

        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);

        // Restrict, not Cascade: the ledger row is the proof the stock is gone, and a disposal has
        // no reversing entry. Deleting a batch must never take that with it.
        builder.HasOne<InventoryTransaction>().WithMany().HasForeignKey(x => x.InventoryTransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DisposalRequest>().WithMany().HasForeignKey(x => x.DisposalRequestId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.DestructionBatchId, x.MedicationProductId });
        builder.HasIndex(x => x.Reason);
    }
}
