using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class RecordRetentionPolicyConfiguration : IEntityTypeConfiguration<RecordRetentionPolicy>
{
    public void Configure(EntityTypeBuilder<RecordRetentionPolicy> builder)
    {
        builder.ToTable("RecordRetentionPolicies", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Category).IsRequired();
        builder.Property(p => p.RetentionYears).IsRequired();
        builder.Property(p => p.EffectiveFrom).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>()
            .WithMany()
            .HasForeignKey(p => p.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.Category, p.FacilityId });
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
