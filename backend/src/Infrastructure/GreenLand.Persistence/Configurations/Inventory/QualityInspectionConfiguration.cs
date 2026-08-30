using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class QualityInspectionConfiguration : IEntityTypeConfiguration<QualityInspection>
{
    public void Configure(EntityTypeBuilder<QualityInspection> builder)
    {
        builder.ToTable("QualityInspections", "inventory");

        builder.HasKey(q => q.Id);

        builder.Property(q => q.Number).HasMaxLength(32).IsRequired();
        builder.Property(q => q.GoodsReceiptId).IsRequired();
        builder.Property(q => q.InspectorUserId).IsRequired();
        builder.Property(q => q.InspectedAt).IsRequired();
        builder.Property(q => q.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(q => q.Notes).HasMaxLength(1024);

        builder.Property(q => q.CreatedAt).IsRequired();
        builder.Property(q => q.RowVersion).IsConcurrencyToken();

        builder.HasOne<GoodsReceipt>().WithMany().HasForeignKey(q => q.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(q => q.Lines)
            .WithOne()
            .HasForeignKey(l => l.QualityInspectionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(q => q.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(q => q.Number).IsUnique();
        builder.HasIndex(q => q.GoodsReceiptId);
        builder.HasIndex(q => q.Status);
    }
}

public sealed class QualityInspectionLineConfiguration : IEntityTypeConfiguration<QualityInspectionLine>
{
    public void Configure(EntityTypeBuilder<QualityInspectionLine> builder)
    {
        builder.ToTable("QualityInspectionLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.QualityInspectionId).IsRequired();
        builder.Property(l => l.GoodsReceiptLineId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.ReceivedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.AcceptedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.RejectedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.DamagedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.MissingQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.ExtraQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.Outcome).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(l => l.Disposition).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(l => l.Notes).HasMaxLength(1024);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<GoodsReceiptLine>().WithMany().HasForeignKey(l => l.GoodsReceiptLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.QualityInspectionId);

        // One decision per received batch: a second inspection line for the same batch would double
        // the status-move the accept/reject posting derives from it.
        builder.HasIndex(l => l.GoodsReceiptLineId).IsUnique();
    }
}
