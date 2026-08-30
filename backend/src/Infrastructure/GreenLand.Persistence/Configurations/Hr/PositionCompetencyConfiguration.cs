using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PositionCompetencyConfiguration : IEntityTypeConfiguration<PositionCompetency>
{
    public void Configure(EntityTypeBuilder<PositionCompetency> builder)
    {
        builder.ToTable("PositionCompetencies", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.RequiredLevel).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Position>().WithMany().HasForeignKey(p => p.PositionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Competency>().WithMany().HasForeignKey(p => p.CompetencyId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => new { p.PositionId, p.CompetencyId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
