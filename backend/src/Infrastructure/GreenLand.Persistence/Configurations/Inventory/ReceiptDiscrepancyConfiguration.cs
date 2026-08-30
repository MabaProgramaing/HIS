using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ReceiptDiscrepancyConfiguration : IEntityTypeConfiguration<ReceiptDiscrepancy>
{
    public void Configure(EntityTypeBuilder<ReceiptDiscrepancy> builder)
    {
        builder.ToTable("ReceiptDiscrepancies", "inventory");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.GoodsReceiptId).IsRequired();
        builder.Property(d => d.Type).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(d => d.Description).HasMaxLength(1024).IsRequired();
        builder.Property(d => d.Resolution).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(d => d.ResolutionNote).HasMaxLength(1024);
        builder.Property(d => d.ExpectedQuantity).HasPrecision(18, 4);
        builder.Property(d => d.ActualQuantity).HasPrecision(18, 4);
        builder.Property(d => d.DamagedQuantity).HasPrecision(18, 4);
        builder.Property(d => d.RecordedTemperatureCelsius).HasPrecision(9, 2);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<GoodsReceiptLine>().WithMany().HasForeignKey(d => d.GoodsReceiptLineId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => d.GoodsReceiptId);
        builder.HasIndex(d => d.Resolution);
    }
}
