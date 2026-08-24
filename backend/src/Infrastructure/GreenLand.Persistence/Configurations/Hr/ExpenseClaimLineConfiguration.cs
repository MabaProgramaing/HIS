using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ExpenseClaimLineConfiguration : IEntityTypeConfiguration<ExpenseClaimLine>
{
    public void Configure(EntityTypeBuilder<ExpenseClaimLine> builder)
    {
        builder.ToTable("ExpenseClaimLines", "hr");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Category).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(l => l.Currency).HasMaxLength(3).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(1000);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<ExpenseClaim>().WithMany().HasForeignKey(l => l.ExpenseClaimId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(l => l.ExpenseClaimId);
        builder.HasIndex(l => l.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
