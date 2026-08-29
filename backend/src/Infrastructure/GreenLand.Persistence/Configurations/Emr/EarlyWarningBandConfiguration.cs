using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class EarlyWarningBandConfiguration : IEntityTypeConfiguration<EarlyWarningBand>
{
    public void Configure(EntityTypeBuilder<EarlyWarningBand> builder)
    {
        builder.ToTable("EarlyWarningBands", "emr");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.Parameter).IsRequired().HasConversion<string>().HasMaxLength(40);
        builder.Property(b => b.MinValue).HasPrecision(8, 2);
        builder.Property(b => b.MaxValue).HasPrecision(8, 2);
        builder.Property(b => b.TextValue).HasMaxLength(100);
        builder.Property(b => b.Points).IsRequired();
        builder.Property(b => b.Source).IsRequired().HasMaxLength(200);

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasIndex(b => new { b.Parameter, b.IsActive });
    }
}
