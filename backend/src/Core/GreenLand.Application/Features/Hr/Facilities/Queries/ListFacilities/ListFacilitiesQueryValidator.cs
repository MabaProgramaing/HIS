using FluentValidation;

namespace GreenLand.Application.Features.Hr.Facilities.Queries.ListFacilities;

public sealed class ListFacilitiesQueryValidator : AbstractValidator<ListFacilitiesQuery>
{
    public ListFacilitiesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
