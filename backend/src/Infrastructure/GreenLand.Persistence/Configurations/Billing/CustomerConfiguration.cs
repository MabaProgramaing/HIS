using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers", "billing");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(256);
        builder.Property(c => c.CreditLimit).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.PaymentTermsDays).IsRequired();
        builder.Property(c => c.CreditAction).HasConversion<string>().HasMaxLength(24);
        builder.Property(c => c.IsActive).IsRequired();
        builder.Property(c => c.CurrencyCode).HasMaxLength(3);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<CustomerGroup>().WithMany().HasForeignKey(c => c.CustomerGroupId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.Code).IsUnique();

        // One billing account per patient.
        builder.HasIndex(c => c.PatientId).IsUnique().HasFilter("\"PatientId\" IS NOT NULL");
        builder.HasOne<GreenLand.Domain.Entities.Emr.Patient>().WithMany().HasForeignKey(c => c.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.CustomerGroupId);
    }
}
