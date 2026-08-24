using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ClinicalNoteAmendmentConfiguration : IEntityTypeConfiguration<ClinicalNoteAmendment>
{
    public void Configure(EntityTypeBuilder<ClinicalNoteAmendment> builder)
    {
        builder.ToTable("ClinicalNoteAmendments", "emr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.ClinicalNoteId).IsRequired();
        builder.Property(a => a.AmendmentType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.AmendedText).IsRequired();
        builder.Property(a => a.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.AmendedBy).IsRequired();
        builder.Property(a => a.AmendedAt).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalNote>()
            .WithMany()
            .HasForeignKey(a => a.ClinicalNoteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(a => a.AmendedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.ClinicalNoteId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
