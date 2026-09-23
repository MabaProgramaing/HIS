using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Clean-room work areas, their limits, their readings and the excursions those raise (HIS-112, spec §34).</summary>
public sealed class CleanRoomWorkAreaConfiguration : IEntityTypeConfiguration<CleanRoomWorkArea>
{
    public void Configure(EntityTypeBuilder<CleanRoomWorkArea> builder)
    {
        builder.ToTable("CleanRoomWorkAreas", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyLocation>().WithMany()
            .HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Limits).WithOne()
            .HasForeignKey(l => l.CleanRoomWorkAreaId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Limits).UsePropertyAccessMode(PropertyAccessMode.Field);

        // One code per location: "ISO5-A" has to mean one hood, or a reading recorded against it
        // says nothing about where it was taken.
        builder.HasIndex(x => new { x.PharmacyLocationId, x.Code }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class EnvironmentalLimitConfiguration : IEntityTypeConfiguration<EnvironmentalLimit>
{
    public void Configure(EntityTypeBuilder<EnvironmentalLimit> builder)
    {
        builder.ToTable("EnvironmentalLimits", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Parameter).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Minimum).HasPrecision(18, 4);
        builder.Property(x => x.Maximum).HasPrecision(18, 4);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasIndex(x => new { x.CleanRoomWorkAreaId, x.Parameter }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class EnvironmentalReadingConfiguration : IEntityTypeConfiguration<EnvironmentalReading>
{
    public void Configure(EntityTypeBuilder<EnvironmentalReading> builder)
    {
        builder.ToTable("EnvironmentalReadings", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RecordedAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CleanRoomWorkArea>().WithMany()
            .HasForeignKey(x => x.CleanRoomWorkAreaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Values).WithOne()
            .HasForeignKey(v => v.EnvironmentalReadingId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Values).UsePropertyAccessMode(PropertyAccessMode.Field);

        // The release gate asks "which readings for this area", every time a batch is released.
        builder.HasIndex(x => new { x.CleanRoomWorkAreaId, x.RecordedAt });
    }
}

public sealed class EnvironmentalReadingValueConfiguration : IEntityTypeConfiguration<EnvironmentalReadingValue>
{
    public void Configure(EntityTypeBuilder<EnvironmentalReadingValue> builder)
    {
        builder.ToTable("EnvironmentalReadingValues", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Parameter).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Value).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasIndex(x => x.EnvironmentalReadingId);
    }
}

public sealed class EnvironmentalExcursionConfiguration : IEntityTypeConfiguration<EnvironmentalExcursion>
{
    public void Configure(EntityTypeBuilder<EnvironmentalExcursion> builder)
    {
        builder.ToTable("EnvironmentalExcursions", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ExcursionNumber).HasMaxLength(64).IsRequired();
        builder.Property(x => x.StartedAt).IsRequired();
        builder.Property(x => x.Decision).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.DecisionNotes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CleanRoomWorkArea>().WithMany()
            .HasForeignKey(x => x.CleanRoomWorkAreaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EnvironmentalReading>().WithMany()
            .HasForeignKey(x => x.DetectedByReadingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EnvironmentalReading>().WithMany()
            .HasForeignKey(x => x.ResolvedByReadingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Preparations).WithOne()
            .HasForeignKey(p => p.EnvironmentalExcursionId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Preparations).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.ExcursionNumber).IsUnique().HasFilter("\"IsDeleted\" = false");

        // At most one open excursion per area: a second one would split the window, and a batch would
        // fall inside one and outside the other.
        builder.HasIndex(x => x.CleanRoomWorkAreaId)
            .IsUnique()
            .HasFilter("\"EndedAt\" IS NULL AND \"IsDeleted\" = false");

        builder.HasIndex(x => x.Decision);
    }
}

public sealed class EnvironmentalExcursionPreparationConfiguration : IEntityTypeConfiguration<EnvironmentalExcursionPreparation>
{
    public void Configure(EntityTypeBuilder<EnvironmentalExcursionPreparation> builder)
    {
        builder.ToTable("EnvironmentalExcursionPreparations", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.BatchNumber).HasMaxLength(32).IsRequired();
        builder.Property(x => x.StatusAtSweep).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CompoundedPreparation>().WithMany()
            .HasForeignKey(x => x.CompoundedPreparationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.EnvironmentalExcursionId, x.CompoundedPreparationId })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        // "Which excursions covered this batch" is the question the batch record asks.
        builder.HasIndex(x => x.CompoundedPreparationId);
    }
}
