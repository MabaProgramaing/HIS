using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class DocumentNumberPolicyConfiguration : IEntityTypeConfiguration<DocumentNumberPolicy>
{
    public void Configure(EntityTypeBuilder<DocumentNumberPolicy> builder)
    {
        builder.ToTable("DocumentNumberPolicies", "shared");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.DocumentTypeKey).HasMaxLength(32).IsRequired();
        builder.Property(p => p.Prefix).HasMaxLength(16).IsRequired();
        builder.Property(p => p.Separator).HasMaxLength(4).IsRequired();
        builder.Property(p => p.Padding).IsRequired();
        builder.Property(p => p.IncludeYear).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        // One policy per document type per facility, and one fallback per type. A second row would
        // otherwise let whichever the query returned first decide how numbers look.
        builder.HasIndex(p => new { p.DocumentTypeKey, p.FacilityId }).IsUnique();

        builder.HasQueryFilter(p => !p.IsDeleted);
    }
}
