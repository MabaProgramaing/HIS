using FluentValidation;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Queries.ListSalaryBands;

public sealed class ListSalaryBandsQueryValidator : AbstractValidator<ListSalaryBandsQuery>
{
    public ListSalaryBandsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
