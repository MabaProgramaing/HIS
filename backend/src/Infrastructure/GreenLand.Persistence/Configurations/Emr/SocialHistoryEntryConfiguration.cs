using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class SocialHistoryEntryConfiguration : IEntityTypeConfiguration<SocialHistoryEntry>
{
    public void Configure(EntityTypeBuilder<SocialHistoryEntry> builder)
    {
        builder.ToTable("SocialHistoryEntries", "emr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.PatientId).IsRequired();
        builder.Property(e => e.Category).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.Detail).HasMaxLength(1000).IsRequired();
        builder.Property(e => e.RecordedAt).IsRequired();

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(e => e.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.PatientId);
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
