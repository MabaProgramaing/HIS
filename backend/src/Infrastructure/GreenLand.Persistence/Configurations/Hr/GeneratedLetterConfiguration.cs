using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class GeneratedLetterConfiguration : IEntityTypeConfiguration<GeneratedLetter>
{
    public void Configure(EntityTypeBuilder<GeneratedLetter> builder)
    {
        builder.ToTable("GeneratedLetters", "hr");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.LetterNumber).HasMaxLength(64).IsRequired();
        builder.Property(l => l.RenderedContent).HasMaxLength(20000).IsRequired();
        builder.Property(l => l.GeneratedBy).HasMaxLength(256).IsRequired();
        builder.Property(l => l.SignedBy).HasMaxLength(256);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<LetterTemplate>().WithMany().HasForeignKey(l => l.TemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.LetterNumber).IsUnique();
        builder.HasIndex(l => l.EmployeeId);
        builder.HasIndex(l => l.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
