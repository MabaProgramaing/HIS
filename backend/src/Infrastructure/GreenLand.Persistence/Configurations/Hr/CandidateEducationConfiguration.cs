using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CandidateEducationConfiguration : IEntityTypeConfiguration<CandidateEducation>
{
    public void Configure(EntityTypeBuilder<CandidateEducation> builder)
    {
        builder.ToTable("CandidateEducations", "hr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Institution).HasMaxLength(300).IsRequired();
        builder.Property(e => e.Degree).HasMaxLength(200).IsRequired();
        builder.Property(e => e.FieldOfStudy).HasMaxLength(200);
        builder.Property(e => e.GradeOrGpa).HasMaxLength(50);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Candidate>().WithMany().HasForeignKey(e => e.CandidateId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => e.CandidateId);
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
