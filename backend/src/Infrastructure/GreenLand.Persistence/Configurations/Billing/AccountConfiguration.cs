using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts", "billing");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Code).HasMaxLength(32).IsRequired();
        builder.Property(a => a.Name).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Type).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(a => a.IsPostingAccount).IsRequired();
        builder.Property(a => a.IsActive).IsRequired();
        builder.Property(a => a.IsCashAccount).IsRequired();
        builder.Property(a => a.CashFlowCategory).HasConversion<string>().HasMaxLength(32);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasIndex(a => a.Code).IsUnique();

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(a => a.ParentAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(a => a.NormalBalance);
    }
}
