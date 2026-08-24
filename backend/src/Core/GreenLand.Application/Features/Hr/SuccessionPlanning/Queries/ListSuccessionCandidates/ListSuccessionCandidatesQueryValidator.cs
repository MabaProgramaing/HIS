using FluentValidation;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.ListSuccessionCandidates;

public sealed class ListSuccessionCandidatesQueryValidator : AbstractValidator<ListSuccessionCandidatesQuery>
{
    public ListSuccessionCandidatesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
