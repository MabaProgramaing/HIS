using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PreEmploymentCheckConfiguration : IEntityTypeConfiguration<PreEmploymentCheck>
{
    public void Configure(EntityTypeBuilder<PreEmploymentCheck> builder)
    {
        builder.ToTable("PreEmploymentChecks", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.CheckType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.Notes).HasMaxLength(2000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<JobApplication>().WithMany().HasForeignKey(c => c.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.VerifiedByEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.ApplicationId, c.CheckType }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
