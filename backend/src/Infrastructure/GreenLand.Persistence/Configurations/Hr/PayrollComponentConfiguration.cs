using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PayrollComponentConfiguration : IEntityTypeConfiguration<PayrollComponent>
{
    public void Configure(EntityTypeBuilder<PayrollComponent> builder)
    {
        builder.ToTable("PayrollComponents", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.ArabicName).HasMaxLength(200);
        builder.Property(c => c.ComponentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(c => c.CalculationMethod).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(c => c.SourceEventType).HasConversion<string>().HasMaxLength(30);
        builder.Property(c => c.RateValue).HasPrecision(18, 4);
        builder.Property(c => c.CalculationOrder).IsRequired();
        builder.Property(c => c.RequiresManualAmountPerRun).IsRequired();
        builder.Property(c => c.EmployeeType).HasConversion<string>().HasMaxLength(30);
        builder.Property(c => c.IsActive).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(c => c.FacilityId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.Code).IsUnique();
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
