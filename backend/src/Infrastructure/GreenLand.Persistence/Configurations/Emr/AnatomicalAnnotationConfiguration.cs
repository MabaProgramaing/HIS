using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class AnatomicalAnnotationConfiguration : IEntityTypeConfiguration<AnatomicalAnnotation>
{
    public void Configure(EntityTypeBuilder<AnatomicalAnnotation> builder)
    {
        builder.ToTable("AnatomicalAnnotations", "emr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.AnatomicalFindingId).IsRequired();
        builder.Property(a => a.BodyMapView).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(a => a.CoordinateX).IsRequired().HasPrecision(5, 4);
        builder.Property(a => a.CoordinateY).IsRequired().HasPrecision(5, 4);
        builder.Property(a => a.RegionId).HasMaxLength(100);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<AnatomicalFinding>()
            .WithMany()
            .HasForeignKey(a => a.AnatomicalFindingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => new { a.AnatomicalFindingId, a.BodyMapView });
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
