using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CredentialConfiguration : IEntityTypeConfiguration<Credential>
{
    public void Configure(EntityTypeBuilder<Credential> builder)
    {
        builder.ToTable("Credentials", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(c => c.CredentialNumber).HasMaxLength(100).IsRequired();
        builder.Property(c => c.IssuingAuthority).HasMaxLength(300).IsRequired();
        builder.Property(c => c.IssuingCountry).HasMaxLength(100);
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.VerifiedBy).HasMaxLength(256);
        builder.Property(c => c.VerificationMethod).HasMaxLength(200);
        builder.Property(c => c.VerificationSource).HasMaxLength(200);
        builder.Property(c => c.Notes).HasMaxLength(2000);
        builder.Property(c => c.Restrictions).HasMaxLength(2000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Credential>().WithMany().HasForeignKey(c => c.SupersedesCredentialId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.EmployeeId);
        builder.HasIndex(c => c.ExpiryDate);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
