namespace GreenLand.Application.Features.Emr.Appointments;

public static class AppointmentPermissions
{
    public const string Read = "emr:appointments:read";

    public const string Write = "emr:appointments:write";

    /// <summary>Setting a clinic's weekly hours is an administrative act, apart from booking into them.</summary>
    public const string ManageSchedules = "emr:clinic-schedules:manage";

    /// <summary>Whether, how and in what words patients are messaged about their appointments.</summary>
    public const string ManageReminders = "emr:appointment-reminders:manage";
}
