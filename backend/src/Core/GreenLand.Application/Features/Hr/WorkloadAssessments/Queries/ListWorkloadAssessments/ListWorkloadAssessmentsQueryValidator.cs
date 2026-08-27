using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.ListWorkloadAssessments;

public sealed class ListWorkloadAssessmentsQueryValidator : AbstractValidator<ListWorkloadAssessmentsQuery>
{
    public ListWorkloadAssessmentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
