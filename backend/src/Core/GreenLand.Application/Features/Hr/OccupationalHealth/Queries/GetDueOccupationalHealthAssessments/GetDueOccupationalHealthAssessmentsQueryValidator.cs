using FluentValidation;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Queries.GetDueOccupationalHealthAssessments;

public sealed class GetDueOccupationalHealthAssessmentsQueryValidator : AbstractValidator<GetDueOccupationalHealthAssessmentsQuery>
{
    public GetDueOccupationalHealthAssessmentsQueryValidator()
    {
        RuleFor(x => x.DaysAhead).GreaterThan(0);
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
