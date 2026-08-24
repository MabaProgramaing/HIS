using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class InsurancePlanConfiguration : IEntityTypeConfiguration<InsurancePlan>
{
    public void Configure(EntityTypeBuilder<InsurancePlan> builder)
    {
        builder.ToTable("InsurancePlans", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).HasMaxLength(50).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(256).IsRequired();
        builder.Property(p => p.CoverageType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.DefaultEmployeeContribution).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.DefaultEmployerContribution).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.CoverageDetails).HasMaxLength(2000);
        builder.Property(p => p.IsActive).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<InsuranceProvider>().WithMany().HasForeignKey(p => p.InsuranceProviderId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.Code).IsUnique();
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
