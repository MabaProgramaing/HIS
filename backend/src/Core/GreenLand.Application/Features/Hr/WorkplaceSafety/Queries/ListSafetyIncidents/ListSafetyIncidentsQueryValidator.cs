using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Queries.ListSafetyIncidents;

public sealed class ListSafetyIncidentsQueryValidator : AbstractValidator<ListSafetyIncidentsQuery>
{
    public ListSafetyIncidentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
