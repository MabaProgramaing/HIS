using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class BusinessRuleDefinitionConfiguration : IEntityTypeConfiguration<BusinessRuleDefinition>
{
    public void Configure(EntityTypeBuilder<BusinessRuleDefinition> builder)
    {
        builder.ToTable("BusinessRuleDefinitions", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Key).HasMaxLength(200).IsRequired();
        builder.Property(r => r.Name).HasMaxLength(256).IsRequired();
        builder.Property(r => r.Category).HasMaxLength(150).IsRequired();
        builder.Property(r => r.ConditionJson).HasColumnType("jsonb").IsRequired();
        builder.Property(r => r.ActionsJson).HasColumnType("jsonb").IsRequired();
        builder.Property(r => r.Priority).IsRequired();
        builder.Property(r => r.EffectiveFrom).IsRequired();
        builder.Property(r => r.IsActive).IsRequired();
        builder.Property(r => r.Version).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasIndex(r => r.Category);
        builder.HasIndex(r => new { r.Category, r.IsActive });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
