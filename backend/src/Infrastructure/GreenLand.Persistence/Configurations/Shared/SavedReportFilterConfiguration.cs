using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class SavedReportFilterConfiguration : IEntityTypeConfiguration<SavedReportFilter>
{
    public void Configure(EntityTypeBuilder<SavedReportFilter> builder)
    {
        builder.ToTable("SavedReportFilters", "shared");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.UserId).IsRequired();
        builder.Property(f => f.ReportKey).IsRequired().HasMaxLength(100);
        builder.Property(f => f.Name).IsRequired().HasMaxLength(120);
        builder.Property(f => f.QueryString).IsRequired().HasMaxLength(2000);

        builder.Property(f => f.CreatedAt).IsRequired();
        builder.Property(f => f.RowVersion).IsConcurrencyToken();

        builder.HasIndex(f => new { f.UserId, f.ReportKey });
    }
}
