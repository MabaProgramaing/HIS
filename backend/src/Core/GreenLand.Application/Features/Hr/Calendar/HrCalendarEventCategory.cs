namespace GreenLand.Application.Features.Hr.Calendar;

/// <summary>
/// The 9 real, structured event categories spec §104's HR Calendar aggregates -- one per source table
/// queried by <c>GetHrCalendarEventsQueryHandler</c>. Spec §104 also lists "Important HR events" as a 10th
/// bullet, but that is not a distinct, structured data source anywhere in this codebase (unlike the other
/// 9, it has no owning entity/table); the 9 categories here already are the important HR events this system
/// has real data for, so no 10th category is fabricated.
/// </summary>
public static class HrCalendarEventCategory
{
    public const string PublicHoliday = "PublicHoliday";
    public const string PayrollPeriod = "PayrollPeriod";
    public const string RosterPeriod = "RosterPeriod";
    public const string Training = "Training";
    public const string Interview = "Interview";
    public const string ContractExpiration = "ContractExpiration";
    public const string CredentialExpiration = "CredentialExpiration";
    public const string PerformanceCycle = "PerformanceCycle";
    public const string ProbationReview = "ProbationReview";

    public static readonly IReadOnlyList<string> All =
    [
        PublicHoliday, PayrollPeriod, RosterPeriod, Training, Interview,
        ContractExpiration, CredentialExpiration, PerformanceCycle, ProbationReview
    ];
}
