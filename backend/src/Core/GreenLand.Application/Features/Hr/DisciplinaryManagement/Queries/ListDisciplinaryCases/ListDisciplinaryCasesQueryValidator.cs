using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.ListDisciplinaryCases;

public sealed class ListDisciplinaryCasesQueryValidator : AbstractValidator<ListDisciplinaryCasesQuery>
{
    public ListDisciplinaryCasesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
