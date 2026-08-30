using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class LaborRecordConfiguration : IEntityTypeConfiguration<LaborRecord>
{
    public void Configure(EntityTypeBuilder<LaborRecord> builder)
    {
        builder.ToTable("LaborRecords", "emr");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.PregnancyRecordId).IsRequired();
        builder.Property(l => l.PatientId).IsRequired();
        builder.Property(l => l.StartedAt).IsRequired();
        builder.Property(l => l.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(l => l.CancelledReason).HasMaxLength(1000);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<PregnancyRecord>().WithMany().HasForeignKey(l => l.PregnancyRecordId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(l => l.PatientId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.PregnancyRecordId, l.Status });
        builder.HasIndex(l => l.PatientId);
    }
}

public sealed class LaborObservationConfiguration : IEntityTypeConfiguration<LaborObservation>
{
    public void Configure(EntityTypeBuilder<LaborObservation> builder)
    {
        builder.ToTable("LaborObservations", "emr");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.LaborRecordId).IsRequired();
        builder.Property(o => o.PatientId).IsRequired();
        builder.Property(o => o.ObservedAt).IsRequired();
        builder.Property(o => o.RecordedBy).IsRequired();
        builder.Property(o => o.Liquor).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.MaternalTemperatureCelsius).HasPrecision(4, 1);
        builder.Property(o => o.Notes).HasMaxLength(2000);

        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.RowVersion).IsConcurrencyToken();

        builder.HasOne<LaborRecord>().WithMany().HasForeignKey(o => o.LaborRecordId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(o => new { o.LaborRecordId, o.ObservedAt });
    }
}

public sealed class DeliveryRecordConfiguration : IEntityTypeConfiguration<DeliveryRecord>
{
    public void Configure(EntityTypeBuilder<DeliveryRecord> builder)
    {
        builder.ToTable("DeliveryRecords", "emr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.LaborRecordId).IsRequired();
        builder.Property(d => d.PregnancyRecordId).IsRequired();
        builder.Property(d => d.PatientId).IsRequired();
        builder.Property(d => d.DeliveredAt).IsRequired();
        builder.Property(d => d.Mode).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(d => d.Perineum).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(d => d.AttendedBy).IsRequired();
        builder.Property(d => d.Notes).HasMaxLength(4000);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<LaborRecord>().WithMany().HasForeignKey(d => d.LaborRecordId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(d => d.Newborns)
            .WithOne()
            .HasForeignKey(n => n.DeliveryRecordId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(d => d.Newborns)
            .HasField("_newborns")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(d => d.LaborRecordId).IsUnique();
        builder.HasIndex(d => d.PatientId);
    }
}

public sealed class NewbornRecordConfiguration : IEntityTypeConfiguration<NewbornRecord>
{
    public void Configure(EntityTypeBuilder<NewbornRecord> builder)
    {
        builder.ToTable("NewbornRecords", "emr");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.DeliveryRecordId).IsRequired();
        builder.Property(n => n.BirthOrder).IsRequired();
        builder.Property(n => n.Sex).IsRequired().HasConversion<string>().HasMaxLength(10);
        builder.Property(n => n.Outcome).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(n => n.Notes).HasMaxLength(2000);

        builder.Property(n => n.CreatedAt).IsRequired();
        builder.Property(n => n.RowVersion).IsConcurrencyToken();

        builder.HasIndex(n => new { n.DeliveryRecordId, n.BirthOrder }).IsUnique();
    }
}
