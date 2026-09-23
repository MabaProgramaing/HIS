using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Attachment metadata (spec §44; HIS-092). The bytes live in the shared file store; this row holds
/// only the opaque storage key it handed back.
///
/// There is deliberately no foreign key to the owner: the owner is one of seven different tables,
/// and the alternative -- seven nullable columns with seven constraints -- would make adding the
/// eighth a migration on every attachment row.
/// </summary>
public sealed class PharmacyAttachmentConfiguration : IEntityTypeConfiguration<PharmacyAttachment>
{
    public void Configure(EntityTypeBuilder<PharmacyAttachment> builder)
    {
        builder.ToTable("PharmacyAttachments", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OwnerType).HasConversion<string>().HasMaxLength(48).IsRequired();
        builder.Property(x => x.Classification).HasConversion<string>().HasMaxLength(48).IsRequired();
        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(128).IsRequired();
        builder.Property(x => x.FileSizeBytes).IsRequired();
        builder.Property(x => x.Sha256Hash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.StorageProvider).HasMaxLength(64).IsRequired();
        builder.Property(x => x.StorageKey).HasMaxLength(512).IsRequired();
        builder.Property(x => x.ScanStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.UploadedAt).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.IsCurrent);

        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyAttachment>().WithMany().HasForeignKey(x => x.SupersededByAttachmentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.OwnerType, x.OwnerId });
        builder.HasIndex(x => x.Classification);
        builder.HasIndex(x => new { x.OwnerType, x.OwnerId, x.Classification, x.Version });
    }
}

/// <summary>One download of one attachment (spec §44). A read that leaves the building is an event.</summary>
public sealed class PharmacyAttachmentDownloadConfiguration : IEntityTypeConfiguration<PharmacyAttachmentDownload>
{
    public void Configure(EntityTypeBuilder<PharmacyAttachmentDownload> builder)
    {
        builder.ToTable("PharmacyAttachmentDownloads", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.DownloadedAt).IsRequired();
        builder.Property(x => x.HashVerified).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyAttachment>().WithMany().HasForeignKey(x => x.PharmacyAttachmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PharmacyAttachmentId, x.DownloadedAt });
        builder.HasIndex(x => x.UserId);
    }
}
