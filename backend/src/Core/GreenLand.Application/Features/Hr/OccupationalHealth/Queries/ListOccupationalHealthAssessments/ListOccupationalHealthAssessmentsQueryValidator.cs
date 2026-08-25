using FluentValidation;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Queries.ListOccupationalHealthAssessments;

public sealed class ListOccupationalHealthAssessmentsQueryValidator : AbstractValidator<ListOccupationalHealthAssessmentsQuery>
{
    public ListOccupationalHealthAssessmentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
