using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ApplicationStageHistoryConfiguration : IEntityTypeConfiguration<ApplicationStageHistory>
{
    public void Configure(EntityTypeBuilder<ApplicationStageHistory> builder)
    {
        builder.ToTable("ApplicationStageHistories", "hr");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.FromStage).HasConversion<string>().HasMaxLength(30);
        builder.Property(h => h.ToStage).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(h => h.ChangedBy).HasMaxLength(256);
        builder.Property(h => h.Notes).HasMaxLength(2000);

        builder.Property(h => h.CreatedAt).IsRequired();
        builder.Property(h => h.RowVersion).IsConcurrencyToken();

        builder.HasOne<JobApplication>().WithMany().HasForeignKey(h => h.ApplicationId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(h => h.ApplicationId);
        builder.HasIndex(h => h.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
