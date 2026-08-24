using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class LetterTemplateConfiguration : IEntityTypeConfiguration<LetterTemplate>
{
    public void Configure(EntityTypeBuilder<LetterTemplate> builder)
    {
        builder.ToTable("LetterTemplates", "hr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Code).HasMaxLength(64).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(256).IsRequired();
        builder.Property(t => t.LetterType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(t => t.BodyTemplate).HasMaxLength(16000).IsRequired();
        builder.Property(t => t.IsActive).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasIndex(t => t.Code).IsUnique();
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
