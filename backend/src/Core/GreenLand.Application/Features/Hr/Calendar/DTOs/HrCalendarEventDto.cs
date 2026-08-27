namespace GreenLand.Application.Features.Hr.Calendar.DTOs;

/// <summary>
/// One row of the HR Calendar (spec §104). <see cref="Date"/> is the natural single date for a point-in-time
/// source (a holiday, an interview) and the start date for a ranged source (a payroll/roster/training
/// period, a performance cycle); <see cref="EndDate"/> is set only for the ranged sources so a calendar UI
/// can render a span instead of a single-day marker. <see cref="ReferenceEntityType"/>/<see cref="ReferenceEntityId"/>
/// point back at the real source row (e.g. "PayrollRun"/its Id) so a client can deep-link into that record --
/// this DTO carries no state of its own. <see cref="FacilityId"/> is null for a source with no facility
/// concept (e.g. a company-wide <c>PerformanceReviewCycle</c>) or for a source explicitly scoped to every
/// facility (e.g. a <c>PublicHoliday</c> with a null <c>FacilityId</c>).
/// </summary>
public sealed record HrCalendarEventDto(
    DateOnly Date,
    DateOnly? EndDate,
    string Category,
    string Title,
    string ReferenceEntityType,
    Guid ReferenceEntityId,
    Guid? FacilityId);
