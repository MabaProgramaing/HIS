using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class FacilityConfiguration : IEntityTypeConfiguration<Facility>
{
    public void Configure(EntityTypeBuilder<Facility> builder)
    {
        builder.ToTable("Facilities", "hr");

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Code).HasMaxLength(64).IsRequired();
        builder.Property(f => f.Name).HasMaxLength(300).IsRequired();
        builder.Property(f => f.ArabicName).HasMaxLength(300);
        builder.Property(f => f.Type).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(f => f.Country).HasMaxLength(100);
        builder.Property(f => f.City).HasMaxLength(100);
        builder.Property(f => f.Address).HasMaxLength(500);
        builder.Property(f => f.TimeZone).HasMaxLength(100);
        builder.Property(f => f.Currency).HasMaxLength(3);
        builder.Property(f => f.IsActive).IsRequired();

        builder.Property(f => f.CreatedAt).IsRequired();
        builder.Property(f => f.RowVersion).IsConcurrencyToken();

        builder.HasOne<Organization>()
            .WithMany()
            .HasForeignKey(f => f.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(f => f.Code).IsUnique();
        builder.HasIndex(f => f.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
