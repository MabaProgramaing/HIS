using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class PathologyReportAmendmentConfiguration : IEntityTypeConfiguration<PathologyReportAmendment>
{
    public void Configure(EntityTypeBuilder<PathologyReportAmendment> builder)
    {
        builder.ToTable("PathologyReportAmendments", "emr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.PathologyReportId).IsRequired();
        builder.Property(a => a.AmendedText).HasMaxLength(4000).IsRequired();
        builder.Property(a => a.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.AmendedBy).IsRequired();
        builder.Property(a => a.AmendedAt).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<PathologyReport>().WithMany().HasForeignKey(a => a.PathologyReportId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.AmendedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
