using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class PatientConfiguration : IEntityTypeConfiguration<Patient>
{
    public void Configure(EntityTypeBuilder<Patient> builder)
    {
        builder.ToTable("Patients", "emr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Mrn).HasMaxLength(32).IsRequired();

        builder.OwnsOne(p => p.Name, name =>
        {
            name.Property(n => n.FirstName).HasColumnName("FirstName").HasMaxLength(100).IsRequired();
            name.Property(n => n.LastName).HasColumnName("LastName").HasMaxLength(100).IsRequired();
            name.Property(n => n.MiddleName).HasColumnName("MiddleName").HasMaxLength(100);
        });

        builder.Property(p => p.DateOfBirth).IsRequired();
        builder.Property(p => p.BiologicalSex).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.Gender).HasMaxLength(32);
        builder.Property(p => p.BloodType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.PhoneNumber).HasMaxLength(32);
        builder.Property(p => p.Email).HasMaxLength(256);
        builder.Property(p => p.AddressLine).HasMaxLength(300);
        builder.Property(p => p.City).HasMaxLength(100);
        builder.Property(p => p.NationalId).HasMaxLength(64);
        builder.Property(p => p.IsActive).IsRequired();
        builder.Property(p => p.ConfidentialityLevel).IsRequired().HasConversion<string>().HasMaxLength(16);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => p.Mrn).IsUnique();
        builder.HasIndex(p => p.NationalId).IsUnique().HasFilter("\"NationalId\" IS NOT NULL");
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
