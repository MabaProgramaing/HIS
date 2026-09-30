using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Integration;

public sealed class WebhookSubscriptionConfiguration : IEntityTypeConfiguration<WebhookSubscription>
{
    public void Configure(EntityTypeBuilder<WebhookSubscription> builder)
    {
        builder.ToTable("WebhookSubscriptions", "integration");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Url).HasMaxLength(2000).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.Property(s => s.EventTypeList).HasMaxLength(1000).IsRequired();
        builder.Property(s => s.IsActive).IsRequired();
        builder.Property(s => s.SecretVersion).IsRequired();
        builder.Ignore(s => s.EventTypes);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasIndex(s => s.ClientApplicationId);

        builder.HasOne<ClientApplication>().WithMany().HasForeignKey(s => s.ClientApplicationId).OnDelete(DeleteBehavior.Restrict);
    }
}
