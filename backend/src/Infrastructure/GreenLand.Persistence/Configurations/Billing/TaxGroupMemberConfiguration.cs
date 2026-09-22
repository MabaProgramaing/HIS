using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class TaxGroupMemberConfiguration : IEntityTypeConfiguration<TaxGroupMember>
{
    public void Configure(EntityTypeBuilder<TaxGroupMember> builder)
    {
        builder.ToTable("TaxGroupMembers", "billing");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.SortOrder).IsRequired();
        builder.Property(m => m.IsCompound).IsRequired();

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasOne<TaxCode>().WithMany().HasForeignKey(m => m.TaxCodeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(m => new { m.TaxGroupId, m.TaxCodeId }).IsUnique();
    }
}
