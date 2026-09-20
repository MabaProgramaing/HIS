using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Shared;

public sealed class UserUiPreferenceConfiguration : IEntityTypeConfiguration<UserUiPreference>
{
    public void Configure(EntityTypeBuilder<UserUiPreference> builder)
    {
        builder.ToTable("UserUiPreferences", "shared");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.UserId).IsRequired();
        builder.Property(p => p.Theme).IsRequired().HasMaxLength(16);
        builder.Property(p => p.Density).IsRequired().HasMaxLength(16);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => p.UserId).IsUnique();
    }
}
