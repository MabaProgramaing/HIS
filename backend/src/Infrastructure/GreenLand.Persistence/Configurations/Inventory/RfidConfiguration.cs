using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class RfidTagConfiguration : IEntityTypeConfiguration<RfidTag>
{
    public void Configure(EntityTypeBuilder<RfidTag> builder)
    {
        builder.ToTable("RfidTags", "inventory");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Epc).HasMaxLength(128).IsRequired();
        builder.Property(t => t.Scheme).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.DecodedGtin).HasMaxLength(14);
        builder.Property(t => t.DecodedSerial).HasMaxLength(40);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.AssignedAt).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(t => t.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(t => t.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockSerial>().WithMany().HasForeignKey(t => t.StockSerialId).OnDelete(DeleteBehavior.Restrict);

        // An EPC identifies one physical tag, so two rows claiming the same one means a cloned tag or
        // a double registration -- both worth refusing at the database rather than resolving by luck.
        builder.HasIndex(t => t.Epc).IsUnique();
        builder.HasIndex(t => t.DecodedGtin).HasFilter("\"DecodedGtin\" IS NOT NULL");
        builder.HasIndex(t => new { t.ItemId, t.Status });

        builder.HasQueryFilter(t => !t.IsDeleted);
    }
}

public sealed class RfidReadConfiguration : IEntityTypeConfiguration<RfidRead>
{
    public void Configure(EntityTypeBuilder<RfidRead> builder)
    {
        builder.ToTable("RfidReads", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Epc).HasMaxLength(128).IsRequired();
        builder.Property(r => r.ReaderCode).HasMaxLength(64).IsRequired();
        builder.Property(r => r.ReadAt).IsRequired();
        builder.Property(r => r.SignalStrength);
        builder.Property(r => r.IsUnknownTag).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<RfidTag>().WithMany().HasForeignKey(r => r.RfidTagId).OnDelete(DeleteBehavior.Restrict);

        // "What went past this reader recently" is the query the estate generates constantly.
        builder.HasIndex(r => new { r.ReaderCode, r.ReadAt });
        builder.HasIndex(r => new { r.Epc, r.ReadAt });

        // Reads are append-only observations. Nothing edits them, so nothing soft-deletes them either,
        // but the filter stays consistent with every other inventory table.
        builder.HasQueryFilter(r => !r.IsDeleted);
    }
}
