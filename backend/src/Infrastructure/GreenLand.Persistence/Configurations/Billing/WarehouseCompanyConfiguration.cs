using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class WarehouseCompanyConfiguration : IEntityTypeConfiguration<WarehouseCompany>
{
    public void Configure(EntityTypeBuilder<WarehouseCompany> builder)
    {
        builder.ToTable("WarehouseCompanies", "billing");

        builder.HasKey(w => w.Id);

        builder.Property(w => w.CreatedAt).IsRequired();
        builder.Property(w => w.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(w => w.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(w => w.CompanyId).OnDelete(DeleteBehavior.Restrict);

        // One company per warehouse.
        builder.HasIndex(w => w.WarehouseId).IsUnique();
        builder.HasIndex(w => w.CompanyId);
    }
}
