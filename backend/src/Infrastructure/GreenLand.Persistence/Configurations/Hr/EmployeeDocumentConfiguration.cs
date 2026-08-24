using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeeDocumentConfiguration : IEntityTypeConfiguration<EmployeeDocument>
{
    public void Configure(EntityTypeBuilder<EmployeeDocument> builder)
    {
        builder.ToTable("EmployeeDocuments", "hr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.DocumentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(d => d.DocumentNumber).HasMaxLength(128);
        builder.Property(d => d.Issuer).HasMaxLength(256);
        builder.Property(d => d.Country).HasMaxLength(128);
        builder.Property(d => d.Version).IsRequired();
        builder.Property(d => d.IsCurrentVersion).IsRequired();
        builder.Property(d => d.VerificationStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(d => d.VerifiedBy).HasMaxLength(256);
        builder.Property(d => d.VerificationNotes).HasMaxLength(2000);
        builder.Property(d => d.ConfidentialityLevel).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(d => d.FileName).HasMaxLength(256).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(128).IsRequired();
        builder.Property(d => d.FileSizeBytes).IsRequired();
        builder.Property(d => d.StoragePath).HasMaxLength(1024).IsRequired();
        builder.Property(d => d.Sha256Hash).HasMaxLength(64).IsRequired();
        builder.Property(d => d.RelatedEntityType).HasMaxLength(64);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(d => d.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EmployeeDocument>().WithMany().HasForeignKey(d => d.SupersedesDocumentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => d.EmployeeId);
        builder.HasIndex(d => new { d.RelatedEntityType, d.RelatedEntityId });
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
