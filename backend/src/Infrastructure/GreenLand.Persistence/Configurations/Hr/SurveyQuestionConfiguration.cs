using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class SurveyQuestionConfiguration : IEntityTypeConfiguration<SurveyQuestion>
{
    public void Configure(EntityTypeBuilder<SurveyQuestion> builder)
    {
        builder.ToTable("SurveyQuestions", "hr");

        builder.HasKey(q => q.Id);

        builder.Property(q => q.Text).HasMaxLength(1000).IsRequired();
        builder.Property(q => q.QuestionType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(q => q.DisplayOrder).IsRequired();

        builder.Property(q => q.CreatedAt).IsRequired();
        builder.Property(q => q.RowVersion).IsConcurrencyToken();

        builder.HasOne<Survey>().WithMany().HasForeignKey(q => q.SurveyId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(q => q.SurveyId);
        builder.HasIndex(q => q.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
