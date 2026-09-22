using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PostingRuleConfiguration : IEntityTypeConfiguration<PostingRule>
{
    public void Configure(EntityTypeBuilder<PostingRule> builder)
    {
        builder.ToTable("PostingRules", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Event).HasMaxLength(100).IsRequired();
        builder.Property(r => r.IsActive).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(r => r.DebitAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(r => r.CreditAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(r => r.TaxAccountId).OnDelete(DeleteBehavior.Restrict);

        // One rule per event, forever -- a second rule for the same event would make "the" configured
        // mapping ambiguous. UpdatePostingRuleCommand edits this same row's accounts in place.
        builder.HasIndex(r => r.Event).IsUnique();
    }
}
