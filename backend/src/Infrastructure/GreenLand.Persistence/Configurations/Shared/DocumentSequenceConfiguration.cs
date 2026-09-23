using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class DocumentSequenceConfiguration : IEntityTypeConfiguration<DocumentSequence>
{
    public void Configure(EntityTypeBuilder<DocumentSequence> builder)
    {
        builder.ToTable("DocumentSequences", "shared");

        builder.HasKey(s => new { s.DocumentTypeKey, s.Year, s.FacilityId });

        builder.Property(s => s.DocumentTypeKey).HasMaxLength(32);
    }
}
