using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Queries.ListExposureIncidents;

public sealed class ListExposureIncidentsQueryValidator : AbstractValidator<ListExposureIncidentsQuery>
{
    public ListExposureIncidentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
