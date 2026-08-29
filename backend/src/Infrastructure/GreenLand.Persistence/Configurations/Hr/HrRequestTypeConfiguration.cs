using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class HrRequestTypeConfiguration : IEntityTypeConfiguration<HrRequestType>
{
    public void Configure(EntityTypeBuilder<HrRequestType> builder)
    {
        builder.ToTable("HrRequestTypes", "hr");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Code).HasMaxLength(64).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(200).IsRequired();
        builder.Property(t => t.ArabicName).HasMaxLength(200);
        builder.Property(t => t.AllowedInitiator).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.RequiresAttachment).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(1000);
        builder.Property(t => t.IsActive).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasIndex(t => t.Code).IsUnique();
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
