using FluentValidation;

namespace GreenLand.Application.Features.Hr.Letters.Queries.ListGeneratedLetters;

public sealed class ListGeneratedLettersQueryValidator : AbstractValidator<ListGeneratedLettersQuery>
{
    public ListGeneratedLettersQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
