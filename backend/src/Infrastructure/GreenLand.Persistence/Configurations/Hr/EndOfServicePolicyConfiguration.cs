using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EndOfServicePolicyConfiguration : IEntityTypeConfiguration<EndOfServicePolicy>
{
    public void Configure(EntityTypeBuilder<EndOfServicePolicy> builder)
    {
        builder.ToTable("EndOfServicePolicies", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.DaysPerYear).HasPrecision(6, 2).IsRequired();
        builder.Property(p => p.EffectiveFrom).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>()
            .WithMany()
            .HasForeignKey(p => p.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.FacilityId);
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
