using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ExposureFollowUpTestConfiguration : IEntityTypeConfiguration<ExposureFollowUpTest>
{
    public void Configure(EntityTypeBuilder<ExposureFollowUpTest> builder)
    {
        builder.ToTable("ExposureFollowUpTests", "hr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.TestType).HasMaxLength(200).IsRequired();
        builder.Property(t => t.TestDate).IsRequired();
        builder.Property(t => t.Result).HasMaxLength(500);
        builder.Property(t => t.Notes).HasMaxLength(1000);
        builder.Property(t => t.RecordedAt).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<ExposureIncident>().WithMany().HasForeignKey(t => t.ExposureIncidentId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(t => t.ExposureIncidentId);
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
