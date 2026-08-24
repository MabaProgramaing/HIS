using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaims;

public sealed class ListExpenseClaimsQueryValidator : AbstractValidator<ListExpenseClaimsQuery>
{
    public ListExpenseClaimsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
