using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class SurveyResponseConfiguration : IEntityTypeConfiguration<SurveyResponse>
{
    public void Configure(EntityTypeBuilder<SurveyResponse> builder)
    {
        builder.ToTable("SurveyResponses", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.SubmittedAt).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Survey>().WithMany().HasForeignKey(r => r.SurveyId).OnDelete(DeleteBehavior.Cascade);
        // Intentionally no FK constraint on RespondingEmployeeId's nullability behavior beyond Restrict --
        // it stays null forever for an anonymous survey's responses, so there is nothing to cascade.
        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.RespondingEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.SurveyId);
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
