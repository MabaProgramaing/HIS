using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ComplianceExceptionConfiguration : IEntityTypeConfiguration<ComplianceException>
{
    public void Configure(EntityTypeBuilder<ComplianceException> builder)
    {
        builder.ToTable("ComplianceExceptions", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Requirement).HasMaxLength(500).IsRequired();
        builder.Property(c => c.Reason).HasMaxLength(2000).IsRequired();
        builder.Property(c => c.RiskDescription).HasMaxLength(2000);
        builder.Property(c => c.CompensatingControl).HasMaxLength(2000);
        builder.Property(c => c.StartDate).IsRequired();
        builder.Property(c => c.ExpirationDate).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.RevocationReason).HasMaxLength(2000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.ApproverEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.ExpirationDate);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
