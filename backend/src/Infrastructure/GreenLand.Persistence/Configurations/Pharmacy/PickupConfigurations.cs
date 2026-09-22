using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// The outpatient counter: tickets, the hand-over and the counselling record (spec §13, §31; HIS-084).
/// </summary>
public sealed class PickupTicketConfiguration : IEntityTypeConfiguration<PickupTicket>
{
    public void Configure(EntityTypeBuilder<PickupTicket> builder)
    {
        builder.ToTable("PickupTickets", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.TicketNumber).HasMaxLength(32).IsRequired();
        builder.Property(x => x.DailyOrdinal).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);

        // One ticket per order, and one number per location per day.
        builder.HasIndex(x => x.PharmacyOrderId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PharmacyLocationId, x.IssuedOn, x.DailyOrdinal })
            .IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PharmacyLocationId, x.IssuedOn, x.CollectedAt });
    }
}

public sealed class DispenseHandoverConfiguration : IEntityTypeConfiguration<DispenseHandover>
{
    public void Configure(EntityTypeBuilder<DispenseHandover> builder)
    {
        builder.ToTable("DispenseHandovers", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RecipientKind).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.RecipientName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.IdentificationReference).HasMaxLength(100);
        builder.Property(x => x.SignatureDocumentReference).HasMaxLength(200);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Dispense>().WithMany().HasForeignKey(x => x.DispenseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.IdentificationTypeItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.RelationshipItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.HandedOverByUserId).OnDelete(DeleteBehavior.Restrict);

        // One hand-over per dispense: it leaves the counter once.
        builder.HasIndex(x => x.DispenseId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PatientId, x.HandedOverAt });
    }
}

public sealed class CounselingRecordConfiguration : IEntityTypeConfiguration<CounselingRecord>
{
    public void Configure(EntityTypeBuilder<CounselingRecord> builder)
    {
        builder.ToTable("CounselingRecords", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Language).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Dispense>().WithMany().HasForeignKey(x => x.DispenseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PharmacistUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);

        // Restrict, not SetNull: the whole point of naming the version is that the record still
        // resolves years later. A retired leaflet version is retired, never removed (HIS-119).
        builder.HasOne<PatientLeafletVersion>().WithMany()
            .HasForeignKey(x => x.PatientLeafletVersionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Topics).WithOne()
            .HasForeignKey(t => t.CounselingRecordId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Topics).HasField("_topics").UsePropertyAccessMode(PropertyAccessMode.Field);

        // One counselling episode per dispense.
        builder.HasIndex(x => x.DispenseId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PatientId, x.CounseledAt });
        builder.HasIndex(x => x.Status);
    }
}

public sealed class CounselingTopicCoveredConfiguration : IEntityTypeConfiguration<CounselingTopicCovered>
{
    public void Configure(EntityTypeBuilder<CounselingTopicCovered> builder)
    {
        builder.ToTable("CounselingTopicsCovered", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.TopicItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CounselingRecordId, x.TopicItemId }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class CounselingPolicyConfiguration : IEntityTypeConfiguration<CounselingPolicy>
{
    public void Configure(EntityTypeBuilder<CounselingPolicy> builder)
    {
        builder.ToTable("CounselingPolicies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RequireForControlled).IsRequired();
        builder.Property(x => x.RequireForHighAlert).IsRequired();
        builder.Property(x => x.RequireForHazardous).IsRequired();
        builder.Property(x => x.RequireForFirstFill).IsRequired();
        builder.Property(x => x.BlocksHandover).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.FacilityId).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}
