using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Integration;

public sealed class ClientApplicationConfiguration : IEntityTypeConfiguration<ClientApplication>
{
    public void Configure(EntityTypeBuilder<ClientApplication> builder)
    {
        builder.ToTable("ClientApplications", "integration");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Name).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Description).HasMaxLength(500);
        builder.Property(a => a.IsActive).IsRequired();
        builder.Property(a => a.ScopeList).HasMaxLength(4000).IsRequired();
        builder.Ignore(a => a.Scopes);
        builder.Property(a => a.AllowedIpRangeList).HasMaxLength(4000).IsRequired().HasDefaultValue(string.Empty);
        builder.Ignore(a => a.AllowedIpRanges);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasIndex(a => a.Name).IsUnique();
    }
}
