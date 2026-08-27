using FluentValidation;

namespace GreenLand.Application.Features.Hr.Calendar.Queries.GetHrCalendarEvents;

public sealed class GetHrCalendarEventsQueryValidator : AbstractValidator<GetHrCalendarEventsQuery>
{
    public GetHrCalendarEventsQueryValidator()
    {
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).WithMessage("The 'to' date cannot be before the 'from' date.");

        RuleForEach(x => x.Categories)
            .Must(c => HrCalendarEventCategory.All.Contains(c, StringComparer.OrdinalIgnoreCase))
            .WithMessage("'{PropertyValue}' is not a recognized HR Calendar category.");
    }
}
