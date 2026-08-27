using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeeAssetConfiguration : IEntityTypeConfiguration<EmployeeAsset>
{
    public void Configure(EntityTypeBuilder<EmployeeAsset> builder)
    {
        builder.ToTable("EmployeeAssets", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.AssetType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.AssetName).HasMaxLength(200);
        builder.Property(a => a.SerialNumber).HasMaxLength(100);
        builder.Property(a => a.IssueDate).IsRequired();
        builder.Property(a => a.Condition).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.ReturnCondition).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Notes).HasMaxLength(2000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.EmployeeId);
        builder.HasIndex(a => a.Status);
        builder.HasIndex(a => a.SerialNumber);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
