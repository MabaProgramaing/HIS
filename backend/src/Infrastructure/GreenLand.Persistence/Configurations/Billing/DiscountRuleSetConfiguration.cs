using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class DiscountRuleSetConfiguration : IEntityTypeConfiguration<DiscountRuleSet>
{
    public void Configure(EntityTypeBuilder<DiscountRuleSet> builder)
    {
        builder.ToTable("DiscountRuleSets", "billing");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Code).HasMaxLength(32).IsRequired();
        builder.Property(s => s.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(s => s.NameAr).HasMaxLength(200);
        builder.Property(s => s.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(s => s.Direction).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(s => s.Application).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(s => s.EffectiveFrom).IsRequired();
        builder.Property(s => s.IsActive).IsRequired();
        builder.Ignore(s => s.Specificity);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Customer>().WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CustomerGroup>().WithMany().HasForeignKey(s => s.CustomerGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(s => s.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Contract>().WithMany().HasForeignKey(s => s.ContractId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(s => s.Rules)
            .WithOne()
            .HasForeignKey(r => r.DiscountRuleSetId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(s => s.Rules)
            .HasField("_rules")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(s => s.Code).IsUnique();

        // The automatic-candidates lookup filters on exactly these at every invoice.
        builder.HasIndex(s => new { s.Direction, s.Application, s.IsActive });
    }
}
