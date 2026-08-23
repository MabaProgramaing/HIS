using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class AnatomicalStructureConfiguration : IEntityTypeConfiguration<AnatomicalStructure>
{
    public void Configure(EntityTypeBuilder<AnatomicalStructure> builder)
    {
        builder.ToTable("AnatomicalStructures", "emr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Code).HasMaxLength(64).IsRequired();
        builder.Property(s => s.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(s => s.AnatomicalSystem).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.AnatomicalRegion).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.SupportsLaterality).IsRequired();
        builder.Property(s => s.IsActive).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<AnatomicalStructure>()
            .WithMany()
            .HasForeignKey(s => s.ParentStructureId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.Code).IsUnique();
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
