using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BankStatementLineMatchConfiguration : IEntityTypeConfiguration<BankStatementLineMatch>
{
    public void Configure(EntityTypeBuilder<BankStatementLineMatch> builder)
    {
        builder.ToTable("BankStatementLineMatches", "billing");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasOne<BankTransaction>().WithMany().HasForeignKey(m => m.BankTransactionId).OnDelete(DeleteBehavior.Restrict);

        // A given transaction can only ever belong to one active match group -- filtered on
        // IsDeleted so unmatching (a soft delete) frees the transaction up to be matched again,
        // the same reasoning the old single-FK model's own filtered-on-null unique index followed.
        builder.HasIndex(m => m.BankTransactionId).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}
