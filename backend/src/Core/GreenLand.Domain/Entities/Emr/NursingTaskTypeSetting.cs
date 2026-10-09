using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// How long a nursing task of one type ("nursing-task-type" catalog) may run late before it escalates to the
/// ward's charge nurse. A type without a setting uses <see cref="DefaultGraceMinutes"/>.
/// </summary>
public sealed class NursingTaskTypeSetting : AuditableEntity
{
    public const int DefaultGraceMinutes = 30;
    public const int MaxGraceMinutes = 24 * 60;

    public Guid TaskTypeItemId { get; private set; }

    public int GraceMinutes { get; private set; }

    private NursingTaskTypeSetting()
    {
    }

    public static NursingTaskTypeSetting Create(Guid taskTypeItemId, int graceMinutes)
    {
        if (taskTypeItemId == Guid.Empty)
            throw new ArgumentException("A task type is required.", nameof(taskTypeItemId));

        var setting = new NursingTaskTypeSetting { TaskTypeItemId = taskTypeItemId };
        setting.SetGrace(graceMinutes);
        return setting;
    }

    public void SetGrace(int graceMinutes)
    {
        if (graceMinutes is < 0 or > MaxGraceMinutes)
            throw new ArgumentOutOfRangeException(nameof(graceMinutes), $"The grace period is between 0 and {MaxGraceMinutes} minutes.");

        GraceMinutes = graceMinutes;
    }
}
