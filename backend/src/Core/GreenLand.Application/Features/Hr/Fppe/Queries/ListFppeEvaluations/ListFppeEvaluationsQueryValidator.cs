using FluentValidation;

namespace GreenLand.Application.Features.Hr.Fppe.Queries.ListFppeEvaluations;

public sealed class ListFppeEvaluationsQueryValidator : AbstractValidator<ListFppeEvaluationsQuery>
{
    public ListFppeEvaluationsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
