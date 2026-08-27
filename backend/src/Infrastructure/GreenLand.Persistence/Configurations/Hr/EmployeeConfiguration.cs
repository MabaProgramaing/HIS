using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees", "hr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.EmployeeNumber).HasMaxLength(32).IsRequired();

        builder.OwnsOne(e => e.Name, name =>
        {
            name.Property(n => n.FirstName).HasColumnName("FirstName").HasMaxLength(100).IsRequired();
            name.Property(n => n.LastName).HasColumnName("LastName").HasMaxLength(100).IsRequired();
            name.Property(n => n.MiddleName).HasColumnName("MiddleName").HasMaxLength(100);
        });

        builder.Property(e => e.ArabicFullName).HasMaxLength(300);
        builder.Property(e => e.PreferredName).HasMaxLength(150);
        builder.Property(e => e.Gender).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(e => e.DateOfBirth).IsRequired();
        builder.Property(e => e.Nationality).HasMaxLength(100);
        builder.Property(e => e.NationalId).HasMaxLength(64);
        builder.Property(e => e.PassportNumber).HasMaxLength(64);
        builder.Property(e => e.MaritalStatus).HasMaxLength(50);
        builder.Property(e => e.PhoneNumber).HasMaxLength(32);
        builder.Property(e => e.MobileNumber).HasMaxLength(32);
        builder.Property(e => e.PersonalEmail).HasMaxLength(256);
        builder.Property(e => e.WorkEmail).HasMaxLength(256);
        builder.Property(e => e.AddressLine).HasMaxLength(300);
        builder.Property(e => e.City).HasMaxLength(100);
        builder.Property(e => e.Country).HasMaxLength(100);
        builder.Property(e => e.BankName).HasMaxLength(200);
        builder.Property(e => e.BankAccountNumber).HasMaxLength(64);
        builder.Property(e => e.Iban).HasMaxLength(42);
        builder.Property(e => e.HireDate).IsRequired();
        builder.Property(e => e.OriginalHireDate).IsRequired();
        builder.Property(e => e.EmployeeType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(e => e.EmploymentStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.Fte).HasPrecision(4, 2).IsRequired();
        builder.Property(e => e.IsActive).IsRequired();
        builder.Property(e => e.UserId);
        builder.Property(e => e.RehireOfEmployeeId);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Position>().WithMany().HasForeignKey(e => e.CurrentPositionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(e => e.CurrentManagerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(e => e.RehireOfEmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GreenLand.Domain.Entities.Shared.AppUser>().WithMany().HasForeignKey(e => e.AppUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.EmployeeNumber).IsUnique();
        builder.HasIndex(e => e.NationalId).IsUnique().HasFilter("\"NationalId\" IS NOT NULL");
        builder.HasIndex(e => e.UserId).IsUnique().HasFilter("\"UserId\" IS NOT NULL");
        builder.HasIndex(e => e.RehireOfEmployeeId);
        builder.HasIndex(e => e.AppUserId).IsUnique().HasFilter("\"AppUserId\" IS NOT NULL");
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
