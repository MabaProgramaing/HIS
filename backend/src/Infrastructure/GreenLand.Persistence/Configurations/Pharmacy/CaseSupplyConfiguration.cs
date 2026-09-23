using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// What a theatre was given for one surgical case, and what came back (spec §14; HIS-126).
/// Linked to the EMR's <see cref="SurgeryCase"/>: there is no pharmacy-side case entity, because
/// the theatre list already has one and two would disagree about when a case started.
/// </summary>
public sealed class CaseSupplyConfiguration : IEntityTypeConfiguration<CaseSupply>
{
    public void Configure(EntityTypeBuilder<CaseSupply> builder)
    {
        builder.ToTable("CaseSupplies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.OpenedAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.IsOpen);
        builder.Ignore(x => x.HasControlledLine);
        builder.Ignore(x => x.UnexplainedVariances);

        builder.HasOne<SurgeryCase>().WithMany().HasForeignKey(x => x.SurgeryCaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.OpenedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReconciledByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CountedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.WitnessUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ClosedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines).WithOne()
            .HasForeignKey(l => l.CaseSupplyId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);

        // One live supply record per case: two would let the same vial be counted on either and the
        // register would never balance. Cancelled records are excluded so a case can be re-opened.
        builder.HasIndex(x => x.SurgeryCaseId)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"Status\" <> 'Cancelled'");

        builder.HasIndex(x => x.Status);
    }
}

public sealed class CaseSupplyLineConfiguration : IEntityTypeConfiguration<CaseSupplyLine>
{
    public void Configure(EntityTypeBuilder<CaseSupplyLine> builder)
    {
        builder.ToTable("CaseSupplyLines", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.IssuedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.UsedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.WastedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ReturnedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.VarianceReason).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        // Computed from the four counted quantities; storing it would let the stored value and the
        // arithmetic disagree, and the arithmetic is the finding.
        builder.Ignore(x => x.Variance);
        builder.Ignore(x => x.HasVariance);
        builder.Ignore(x => x.IsVarianceExplained);

        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.VarianceReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ControlledDrugRegisterEntry>().WithMany().HasForeignKey(x => x.ControlledRegisterEntryId).OnDelete(DeleteBehavior.Restrict);

        // One line per product and lot on a record: the count at the end is per product, and two
        // lines would make the anaesthetist count the same vial twice.
        builder.HasIndex(x => new { x.CaseSupplyId, x.MedicationProductId, x.StockLotId })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(x => x.IsControlled);
    }
}
