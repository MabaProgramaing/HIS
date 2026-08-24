using FluentValidation;

namespace GreenLand.Application.Features.Hr.CostCenters.Queries.ListCostCenters;

public sealed class ListCostCentersQueryValidator : AbstractValidator<ListCostCentersQuery>
{
    public ListCostCentersQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
