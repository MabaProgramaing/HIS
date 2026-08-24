using FluentValidation;

namespace GreenLand.Application.Features.Hr.Oppe.Queries.ListOppeEvaluations;

public sealed class ListOppeEvaluationsQueryValidator : AbstractValidator<ListOppeEvaluationsQuery>
{
    public ListOppeEvaluationsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
