namespace GreenLand.Domain.Entities.Emr;

public enum ImagingStudyStatus
{
    Ordered = 1,
    Scheduled = 2,
    InProgress = 3,
    Completed = 4,
    Reported = 5,
    Cancelled = 6,
}
