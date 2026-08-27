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

        builder.Property(x => x.PassportNumber).HasMaxLength(50);
        builder.Property(x => x.ExternalIdentifiers).HasMaxLength(1000);
        builder.Property(x => x.ArabicName).HasMaxLength(300);
        builder.Property(x => x.MaritalStatus).HasMaxLength(50);
        builder.Property(x => x.Nationality).HasMaxLength(100);
        builder.Property(x => x.PreferredLanguage).HasMaxLength(100);
        builder.Property(x => x.Occupation).HasMaxLength(200);
        builder.Property(x => x.SecondaryPhoneNumber).HasMaxLength(32);
        builder.Property(x => x.Country).HasMaxLength(100);
        builder.Property(x => x.EmergencyContactName).HasMaxLength(200);
        builder.Property(x => x.EmergencyContactRelation).HasMaxLength(100);
        builder.Property(x => x.EmergencyContactPhone).HasMaxLength(32);
        builder.Property(x => x.GuardianName).HasMaxLength(200);
        builder.Property(x => x.GuardianRelation).HasMaxLength(100);
        builder.Property(x => x.GuardianPhone).HasMaxLength(32);
        builder.Property(x => x.GuardianAuthorizationInfo).HasMaxLength(1000);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.MaritalStatusItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.NationalityItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.PreferredLanguageItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.OccupationItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.CityItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.EmergencyContactRelationItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.GuardianRelationItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.Mrn).IsUnique();
        builder.HasIndex(p => p.NationalId).IsUnique().HasFilter("\"NationalId\" IS NOT NULL");
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
