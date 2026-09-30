using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>The pharmacy device registry and the commands sent to it (HIS-115, spec §43).</summary>
public sealed class PharmacyDeviceConfiguration : IEntityTypeConfiguration<PharmacyDevice>
{
    public void Configure(EntityTypeBuilder<PharmacyDevice> builder)
    {
        builder.ToTable("PharmacyDevices", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Transport).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Endpoint).HasMaxLength(500);
        builder.Property(x => x.VendorName).HasMaxLength(200);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyLocation>().WithMany()
            .HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.Kind);
    }
}

public sealed class PharmacyDeviceCommandConfiguration : IEntityTypeConfiguration<PharmacyDeviceCommand>
{
    public void Configure(EntityTypeBuilder<PharmacyDeviceCommand> builder)
    {
        builder.ToTable("PharmacyDeviceCommands", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.CommandType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Payload).IsRequired();
        builder.Property(x => x.CorrelationKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.DeviceReference).HasMaxLength(128);
        builder.Property(x => x.LastError).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyDevice>().WithMany()
            .HasForeignKey(x => x.PharmacyDeviceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);

        // The replay guard, enforced by the database rather than only by the dispatcher's read: two
        // callers retrying at once must not both get past the check and print two labels.
        builder.HasIndex(x => new { x.PharmacyDeviceId, x.CorrelationKey })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        // The reconciliation sweep reads exactly this.
        builder.HasIndex(x => x.Status);
    }
}
