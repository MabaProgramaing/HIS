using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Instances.Queries.ListWorkflowInstances;

public sealed class ListWorkflowInstancesQueryValidator : AbstractValidator<ListWorkflowInstancesQuery>
{
    public ListWorkflowInstancesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
