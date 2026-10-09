using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.FollowUps.Queries;

/// <summary>One follow-up on the calendar, with the patient it belongs to named.</summary>
public sealed record FollowUpCalendarItemDto(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string PatientMrn,
    Guid? SpecialtyItemId,
    string Specialty,
    DateOnly RecommendedDate,
    Guid? ResponsibleProviderId,
    string? Reason,
    string? AppointmentReference,
    string Status,
    Guid? AppointmentId = null);

/// <summary>
/// Follow-ups falling in a date window, across patients -- the EMR calendar. Optionally narrowed to one
/// responsible provider ("my follow-ups"). The window is capped so a calendar view can never pull the whole
/// follow-up history down in one request.
/// </summary>
public sealed record ListFollowUpCalendarQuery(DateOnly From, DateOnly To, Guid? ResponsibleProviderId = null)
    : IQuery<Result<IReadOnlyList<FollowUpCalendarItemDto>>>, IRequirePermission
{
    /// <summary>A month view shows up to six weeks; anything wider is not a calendar.</summary>
    public const int MaxRangeDays = 62;

    public string PermissionCode => "emr:follow-ups:read";
}

public sealed class ListFollowUpCalendarQueryValidator : AbstractValidator<ListFollowUpCalendarQuery>
{
    public ListFollowUpCalendarQueryValidator()
    {
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From)
            .WithMessage("The end of the range must not be before its start.");
        RuleFor(x => x).Must(x => x.To.DayNumber - x.From.DayNumber <= ListFollowUpCalendarQuery.MaxRangeDays)
            .WithName("Range")
            .WithMessage($"The range may span at most {ListFollowUpCalendarQuery.MaxRangeDays} days.");
        RuleFor(x => x.ResponsibleProviderId).NotEqual(Guid.Empty).When(x => x.ResponsibleProviderId.HasValue);
    }
}

public sealed class ListFollowUpCalendarQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFollowUpCalendarQuery, Result<IReadOnlyList<FollowUpCalendarItemDto>>>
{
    public async Task<Result<IReadOnlyList<FollowUpCalendarItemDto>>> Handle(
        ListFollowUpCalendarQuery request, CancellationToken cancellationToken)
    {
        var followUps = dbContext.FollowUps.AsNoTracking()
            .Where(f => f.RecommendedDate >= request.From && f.RecommendedDate <= request.To);

        if (request.ResponsibleProviderId is { } providerId)
            followUps = followUps.Where(f => f.ResponsibleProviderId == providerId);

        var items = await followUps
            .Join(
                dbContext.Patients.AsNoTracking(),
                f => f.PatientId,
                p => p.Id,
                (f, p) => new FollowUpCalendarItemDto(
                    f.Id, p.Id, p.Name.FirstName, p.Name.LastName, p.Mrn,
                    f.SpecialtyItemId, f.Specialty, f.RecommendedDate, f.ResponsibleProviderId,
                    f.Reason, f.AppointmentReference, f.Status.ToString(), f.AppointmentId))
            .ToListAsync(cancellationToken);

        // Ordered in memory, like the open-encounter board: day first, then patient, so a day's list reads
        // the same way every time it is opened.
        return Result.Success<IReadOnlyList<FollowUpCalendarItemDto>>(
        [
            .. items.OrderBy(i => i.RecommendedDate).ThenBy(i => i.PatientLastName).ThenBy(i => i.PatientFirstName),
        ]);
    }
}
