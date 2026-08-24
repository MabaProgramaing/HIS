using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PublicHolidayConfiguration : IEntityTypeConfiguration<PublicHoliday>
{
    public void Configure(EntityTypeBuilder<PublicHoliday> builder)
    {
        builder.ToTable("PublicHolidays", "hr");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.HolidayDate).IsRequired();
        builder.Property(h => h.Name).HasMaxLength(200).IsRequired();
        builder.Property(h => h.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(h => h.IsActive).IsRequired();

        builder.Property(h => h.CreatedAt).IsRequired();
        builder.Property(h => h.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(h => h.FacilityId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(h => h.HolidayDate);
        builder.HasIndex(h => h.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
