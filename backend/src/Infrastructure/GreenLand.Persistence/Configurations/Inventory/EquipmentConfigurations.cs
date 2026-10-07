using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class EquipmentUnitConfiguration : IEntityTypeConfiguration<EquipmentUnit>
{
    public void Configure(EntityTypeBuilder<EquipmentUnit> builder)
    {
        builder.ToTable("EquipmentUnits", "inventory");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.ItemId).IsRequired();
        builder.Property(u => u.AssetTag).HasMaxLength(32).IsRequired();
        builder.Property(u => u.SerialNumber).HasMaxLength(64);
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(u => u.Notes).HasMaxLength(2000);

        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>()
            .WithMany()
            .HasForeignKey(u => u.ItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Supplier>()
            .WithMany()
            .HasForeignKey(u => u.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        // FacilityId, OrgUnitId, RoomId, CustodianUserId, FixedAssetId and SourceDocumentLineId are
        // deliberately FK-less: they point into HR, EMR and Billing, and this codebase keeps each
        // module's entities independent of the others. The handlers check they exist.

        builder.HasIndex(u => u.AssetTag).IsUnique();

        // Serial numbers are unique per model, not globally -- two manufacturers can and do issue
        // the same string. Filtered because low-value kit genuinely has no serial, and a plain
        // unique index would then allow exactly one unserialised dumbbell per item.
        builder.HasIndex(u => new { u.ItemId, u.SerialNumber })
            .IsUnique()
            .HasFilter("\"SerialNumber\" IS NOT NULL");

        builder.HasIndex(u => u.ItemId);
        builder.HasIndex(u => u.Status);
        builder.HasIndex(u => u.OrgUnitId);
        builder.HasIndex(u => u.RoomId);
        builder.HasIndex(u => u.CustodianUserId);

        // What the warranty sweep reads: due dates on things still worth chasing a warranty for.
        builder.HasIndex(u => u.WarrantyExpiresOn)
            .HasFilter("\"Status\" NOT IN ('Retired', 'Scrapped')");

        // One conversion per source line, so an invoice line cannot become units twice.
        builder.HasIndex(u => u.SourceDocumentLineId)
            .IsUnique()
            .HasFilter("\"SourceDocumentLineId\" IS NOT NULL");

        builder.HasIndex(u => u.FixedAssetId).HasFilter("\"FixedAssetId\" IS NOT NULL");
    }
}

public sealed class EquipmentAssignmentConfiguration : IEntityTypeConfiguration<EquipmentAssignment>
{
    public void Configure(EntityTypeBuilder<EquipmentAssignment> builder)
    {
        builder.ToTable("EquipmentAssignments", "inventory");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.EquipmentUnitId).IsRequired();
        builder.Property(a => a.AssignedAt).IsRequired();
        builder.Property(a => a.AssignedByUserId).IsRequired();
        builder.Property(a => a.Reason).HasMaxLength(200);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        // Cascade, unlike everywhere else in this file: an assignment has no meaning without the
        // unit it assigns, so orphaning one would leave a row saying where nothing is.
        builder.HasOne<EquipmentUnit>()
            .WithMany()
            .HasForeignKey(a => a.EquipmentUnitId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => new { a.EquipmentUnitId, a.AssignedAt });

        // The invariant worth having in the database: a device cannot be in two places at once, and
        // two concurrent transfers must not both succeed.
        builder.HasIndex(a => a.EquipmentUnitId)
            .IsUnique()
            .HasFilter("\"ReleasedAt\" IS NULL")
            .HasDatabaseName("IX_EquipmentAssignments_OneOpenPerUnit");

        builder.HasIndex(a => a.CustodianUserId);
    }
}
