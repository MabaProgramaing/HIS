using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("Suppliers", "inventory");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Code).HasMaxLength(32).IsRequired();
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.Property(s => s.ArabicName).HasMaxLength(300);
        builder.Property(s => s.ContactEmail).HasMaxLength(256);
        builder.Property(s => s.ContactPhone).HasMaxLength(32);
        builder.Property(s => s.IsActive).IsRequired();

        // Commercial standing (spec §26.1), separate from IsActive: a suspension is a sanction with
        // a date and a reason, not an administrative on/off switch.
        builder.Property(s => s.Standing).HasConversion<string>().HasMaxLength(20)
            .IsRequired().HasDefaultValue(GreenLand.Domain.Entities.Inventory.SupplierStanding.Approved);
        builder.Property(s => s.StandingEffectiveFrom);
        builder.Property(s => s.StandingReason).HasMaxLength(1024);

        builder.Ignore(s => s.IsBarredFromOrdering);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasIndex(s => s.Code).IsUnique();
    }
}
