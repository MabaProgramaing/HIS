using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OffboardingClearanceConfiguration : IEntityTypeConfiguration<OffboardingClearance>
{
    public void Configure(EntityTypeBuilder<OffboardingClearance> builder)
    {
        builder.ToTable("OffboardingClearances", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Area).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.Notes).HasMaxLength(2000);
        builder.Property(c => c.CompletedBy).HasMaxLength(200);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<OffboardingCase>().WithMany().HasForeignKey(c => c.OffboardingCaseId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => c.OffboardingCaseId);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
