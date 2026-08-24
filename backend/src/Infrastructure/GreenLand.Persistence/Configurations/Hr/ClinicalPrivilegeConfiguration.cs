using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ClinicalPrivilegeConfiguration : IEntityTypeConfiguration<ClinicalPrivilege>
{
    public void Configure(EntityTypeBuilder<ClinicalPrivilege> builder)
    {
        builder.ToTable("ClinicalPrivileges", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).HasMaxLength(50).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(300).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.Specialty).HasMaxLength(200);
        builder.Property(p => p.RequiredCredentialCategory).HasConversion<string>().HasMaxLength(30);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => p.Code).IsUnique();
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
