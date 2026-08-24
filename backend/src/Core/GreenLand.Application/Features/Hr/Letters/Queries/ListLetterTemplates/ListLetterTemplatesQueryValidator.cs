using FluentValidation;

namespace GreenLand.Application.Features.Hr.Letters.Queries.ListLetterTemplates;

public sealed class ListLetterTemplatesQueryValidator : AbstractValidator<ListLetterTemplatesQuery>
{
    public ListLetterTemplatesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
