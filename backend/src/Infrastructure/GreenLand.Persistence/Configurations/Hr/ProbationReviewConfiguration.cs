using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ProbationReviewConfiguration : IEntityTypeConfiguration<ProbationReview>
{
    public void Configure(EntityTypeBuilder<ProbationReview> builder)
    {
        builder.ToTable("ProbationReviews", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.ReviewType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.ReviewDate).IsRequired();
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.Property(r => r.Outcome).HasConversion<string>().HasMaxLength(30);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<ProbationRecord>().WithMany().HasForeignKey(r => r.RecordId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.ReviewerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.RecordId);
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
