using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PriceListLineConfiguration : IEntityTypeConfiguration<PriceListLine>
{
    public void Configure(EntityTypeBuilder<PriceListLine> builder)
    {
        builder.ToTable("PriceListLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Price).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.MinimumQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.EffectiveFrom).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.PriceListId, l.ItemId });
    }
}
