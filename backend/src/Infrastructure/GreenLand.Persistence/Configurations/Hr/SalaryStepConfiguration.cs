using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class SalaryStepConfiguration : IEntityTypeConfiguration<SalaryStep>
{
    public void Configure(EntityTypeBuilder<SalaryStep> builder)
    {
        builder.ToTable("SalarySteps", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.StepNumber).IsRequired();
        builder.Property(s => s.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.IsActive).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<SalaryBand>().WithMany().HasForeignKey(s => s.SalaryBandId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.SalaryBandId, s.StepNumber }).IsUnique();
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
