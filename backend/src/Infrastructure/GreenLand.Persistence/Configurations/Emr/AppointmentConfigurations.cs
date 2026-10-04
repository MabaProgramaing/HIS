using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ClinicScheduleConfiguration : IEntityTypeConfiguration<ClinicSchedule>
{
    public void Configure(EntityTypeBuilder<ClinicSchedule> builder)
    {
        builder.ToTable("ClinicSchedules", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Department).IsRequired().HasMaxLength(200);
        builder.Property(x => x.DayOfWeek).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.TimeZoneId).IsRequired().HasMaxLength(64);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DepartmentItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ProviderId, x.DayOfWeek });
        builder.HasIndex(x => x.DepartmentItemId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("Appointments", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Department).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Reason).HasMaxLength(300);
        builder.Property(x => x.Notes).HasMaxLength(Appointment.MaxNotesLength);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CancellationReason).HasMaxLength(300);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DepartmentItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.CancellationReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicSchedule>().WithMany().HasForeignKey(x => x.ClinicScheduleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);

        // Two front-desk users booking the same free slot at once both pass the overlap check; the
        // database refuses the second. Cancelled and no-show rows release the slot.
        builder.HasIndex(x => new { x.ProviderId, x.StartAt })
            .IsUnique()
            .HasDatabaseName("IX_Appointments_ProviderId_StartAt_Held")
            .HasFilter("\"IsDeleted\" = false AND \"Status\" IN ('Booked', 'CheckedIn', 'Completed')");

        builder.HasIndex(x => new { x.ClinicDate, x.ProviderId });
        builder.HasIndex(x => new { x.PatientId, x.Status });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
