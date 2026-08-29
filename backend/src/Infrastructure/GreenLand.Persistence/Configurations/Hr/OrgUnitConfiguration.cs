using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OrgUnitConfiguration : IEntityTypeConfiguration<OrgUnit>
{
    public void Configure(EntityTypeBuilder<OrgUnit> builder)
    {
        builder.ToTable("OrgUnits", "hr");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Code).HasMaxLength(64).IsRequired();
        builder.Property(u => u.Name).HasMaxLength(300).IsRequired();
        builder.Property(u => u.ArabicName).HasMaxLength(300);
        builder.Property(u => u.Type).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(u => u.IsActive).IsRequired();

        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>()
            .WithMany()
            .HasForeignKey(u => u.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<OrgUnit>()
            .WithMany()
            .HasForeignKey(u => u.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<CostCenter>()
            .WithMany()
            .HasForeignKey(u => u.CostCenterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Employee>()
            .WithMany()
            .HasForeignKey(u => u.HeadEmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(u => new { u.FacilityId, u.Code }).IsUnique();
        builder.HasIndex(u => u.ParentId);
        builder.HasIndex(u => u.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
