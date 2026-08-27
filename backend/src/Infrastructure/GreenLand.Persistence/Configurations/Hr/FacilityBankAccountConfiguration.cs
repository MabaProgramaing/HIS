using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class FacilityBankAccountConfiguration : IEntityTypeConfiguration<FacilityBankAccount>
{
    public void Configure(EntityTypeBuilder<FacilityBankAccount> builder)
    {
        builder.ToTable("FacilityBankAccounts", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.BankName).HasMaxLength(200).IsRequired();
        builder.Property(a => a.AccountNumber).HasMaxLength(64).IsRequired();
        builder.Property(a => a.Iban).HasMaxLength(64);
        builder.Property(a => a.IsActive).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>()
            .WithMany()
            .HasForeignKey(a => a.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.FacilityId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
