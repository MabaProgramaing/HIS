using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class RequestForQuotationConfiguration : IEntityTypeConfiguration<RequestForQuotation>
{
    public void Configure(EntityTypeBuilder<RequestForQuotation> builder)
    {
        builder.ToTable("RequestsForQuotation", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Number).HasMaxLength(32).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.Version).IsRequired();
        builder.Property(r => r.Notes).HasMaxLength(2000);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.RequestForQuotationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(r => r.Invitations).WithOne().HasForeignKey(i => i.RequestForQuotationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Invitations).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(r => r.Number).IsUnique();
        builder.HasIndex(r => r.Status);
    }
}

public sealed class RfqLineConfiguration : IEntityTypeConfiguration<RfqLine>
{
    public void Configure(EntityTypeBuilder<RfqLine> builder)
    {
        builder.ToTable("RfqLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.RequestForQuotationId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.UomId).IsRequired();
        builder.Property(l => l.SpecNotes).HasMaxLength(1000);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasIndex(l => l.ItemId);
    }
}

public sealed class RfqSupplierInvitationConfiguration : IEntityTypeConfiguration<RfqSupplierInvitation>
{
    public void Configure(EntityTypeBuilder<RfqSupplierInvitation> builder)
    {
        builder.ToTable("RfqSupplierInvitations", "inventory");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.RequestForQuotationId).IsRequired();
        builder.Property(i => i.SupplierId).IsRequired();
        builder.Property(i => i.Response).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.HasOne<Supplier>().WithMany().HasForeignKey(i => i.SupplierId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => new { i.RequestForQuotationId, i.SupplierId }).IsUnique();
    }
}
