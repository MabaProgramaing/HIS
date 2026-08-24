using FluentValidation;

namespace GreenLand.Application.Features.Hr.OrgUnits.Queries.ListOrgUnits;

public sealed class ListOrgUnitsQueryValidator : AbstractValidator<ListOrgUnitsQuery>
{
    public ListOrgUnitsQueryValidator()
    {
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500);
    }
}
