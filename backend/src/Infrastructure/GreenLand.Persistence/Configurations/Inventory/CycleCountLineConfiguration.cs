using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class CycleCountLineConfiguration : IEntityTypeConfiguration<CycleCountLine>
{
    public void Configure(EntityTypeBuilder<CycleCountLine> builder)
    {
        builder.ToTable("CycleCountLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.CycleCountId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.ExpectedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.CountedQuantity).HasPrecision(18, 4);

        builder.Ignore(l => l.Variance);

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.CycleCountId);
    }
}
