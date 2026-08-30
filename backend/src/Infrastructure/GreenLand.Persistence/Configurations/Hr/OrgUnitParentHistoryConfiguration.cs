using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OrgUnitParentHistoryConfiguration : IEntityTypeConfiguration<OrgUnitParentHistory>
{
    public void Configure(EntityTypeBuilder<OrgUnitParentHistory> builder)
    {
        builder.ToTable("OrgUnitParentHistories", "hr");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.EffectiveFrom).IsRequired();

        builder.Property(h => h.CreatedAt).IsRequired();
        builder.Property(h => h.RowVersion).IsConcurrencyToken();

        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(h => h.OrgUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(h => h.ParentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(h => new { h.OrgUnitId, h.EffectiveFrom });
        builder.HasIndex(h => h.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
