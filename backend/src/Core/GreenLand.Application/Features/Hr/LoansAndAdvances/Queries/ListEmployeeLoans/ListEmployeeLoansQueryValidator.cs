using FluentValidation;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.ListEmployeeLoans;

public sealed class ListEmployeeLoansQueryValidator : AbstractValidator<ListEmployeeLoansQuery>
{
    public ListEmployeeLoansQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
