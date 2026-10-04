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

public sealed class AppointmentReminderConfiguration : IEntityTypeConfiguration<AppointmentReminder>
{
    public void Configure(EntityTypeBuilder<AppointmentReminder> builder)
    {
        builder.ToTable("AppointmentReminders", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Channel).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Recipient).HasMaxLength(256);
        builder.Property(x => x.Message).IsRequired().HasMaxLength(AppointmentReminder.MaxMessageLength);
        builder.Property(x => x.Detail).HasMaxLength(AppointmentReminder.MaxDetailLength);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Appointment>().WithMany().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.AppointmentId, x.Kind, x.Channel });
        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class AppointmentReminderSettingsConfiguration : IEntityTypeConfiguration<AppointmentReminderSettings>
{
    public void Configure(EntityTypeBuilder<AppointmentReminderSettings> builder)
    {
        builder.ToTable("AppointmentReminderSettings", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.HospitalNameAr).IsRequired().HasMaxLength(AppointmentReminderSettings.MaxHospitalNameLength);
        builder.Property(x => x.HospitalNameEn).IsRequired().HasMaxLength(AppointmentReminderSettings.MaxHospitalNameLength);
        builder.Property(x => x.ConfirmationTemplateAr).IsRequired().HasMaxLength(AppointmentReminderSettings.MaxTemplateLength);
        builder.Property(x => x.ConfirmationTemplateEn).IsRequired().HasMaxLength(AppointmentReminderSettings.MaxTemplateLength);
        builder.Property(x => x.ReminderTemplateAr).IsRequired().HasMaxLength(AppointmentReminderSettings.MaxTemplateLength);
        builder.Property(x => x.ReminderTemplateEn).IsRequired().HasMaxLength(AppointmentReminderSettings.MaxTemplateLength);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class ClinicQueueEntryConfiguration : IEntityTypeConfiguration<ClinicQueueEntry>
{
    public void Configure(EntityTypeBuilder<ClinicQueueEntry> builder)
    {
        builder.ToTable("ClinicQueueEntries", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Department).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Room).HasMaxLength(200);
        builder.Property(x => x.Source).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Priority).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();
        builder.Ignore(x => x.IsActive);
        builder.Ignore(x => x.DueAt);
        builder.Ignore(x => x.SortKey);

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DepartmentItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.RoomItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Appointment>().WithMany().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);

        // Two desks checking patients in at once both read the same last ticket; the second insert is
        // refused and retried with the next number.
        builder.HasIndex(x => new { x.ProviderId, x.ClinicDate, x.TicketNumber })
            .IsUnique()
            .HasDatabaseName("IX_ClinicQueueEntries_Provider_Day_Ticket")
            .HasFilter("\"IsDeleted\" = false");

        // One live queue place per appointment.
        builder.HasIndex(x => x.AppointmentId)
            .IsUnique()
            .HasFilter("\"AppointmentId\" IS NOT NULL AND \"IsDeleted\" = false");

        builder.HasIndex(x => new { x.ClinicDate, x.Status });
        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
