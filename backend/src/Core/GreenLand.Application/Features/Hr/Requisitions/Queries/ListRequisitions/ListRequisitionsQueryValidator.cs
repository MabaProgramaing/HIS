using FluentValidation;

namespace GreenLand.Application.Features.Hr.Requisitions.Queries.ListRequisitions;

public sealed class ListRequisitionsQueryValidator : AbstractValidator<ListRequisitionsQuery>
{
    public ListRequisitionsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
