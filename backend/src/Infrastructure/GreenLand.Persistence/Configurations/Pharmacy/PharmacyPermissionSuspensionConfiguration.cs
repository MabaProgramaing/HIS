using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>A pharmacist withdrawn from pharmacy work, and from when (spec §42; HIS-098).</summary>
public sealed class PharmacyPermissionSuspensionConfiguration : IEntityTypeConfiguration<PharmacyPermissionSuspension>
{
    public void Configure(EntityTypeBuilder<PharmacyPermissionSuspension> builder)
    {
        builder.ToTable("PharmacyPermissionSuspensions", "pharmacy");

        builder.Property(s => s.Reason).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(s => s.Note).HasMaxLength(2000);
        builder.Property(s => s.LiftNote).HasMaxLength(2000);

        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.Ignore(s => s.IsLifted);

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(s => s.AppUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(s => s.LiftedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Credential>().WithMany()
            .HasForeignKey(s => s.CredentialId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany()
            .HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        // The gate asks "is anything in force against this user today", on every verify and dispense.
        builder.HasIndex(s => new { s.AppUserId, s.LiftedAt, s.EffectiveFrom });
    }
}
