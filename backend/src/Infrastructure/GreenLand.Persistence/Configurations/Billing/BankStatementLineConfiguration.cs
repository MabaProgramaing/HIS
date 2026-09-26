using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BankStatementLineConfiguration : IEntityTypeConfiguration<BankStatementLine>
{
    public void Configure(EntityTypeBuilder<BankStatementLine> builder)
    {
        builder.ToTable("BankStatementLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.TransactionDate).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(1000);
        builder.Property(l => l.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.ReferenceNumber).HasMaxLength(64);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        // Cascade (unlike every other child collection in this codebase, which uses Restrict) is
        // what makes Unmatch()'s in-memory _matches.Clear() actually take effect: EF only marks an
        // orphaned child of a required relationship for deletion when the relationship allows it, and
        // AuditableEntitySaveChangesInterceptor turns that into the same soft-delete every other
        // deletion in this codebase already gets -- nothing is ever physically removed at the SQL
        // level regardless of this setting, so Cascade is safe here.
        builder.HasMany(l => l.Matches)
            .WithOne()
            .HasForeignKey(m => m.BankStatementLineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(l => l.Matches)
            .HasField("_matches")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
