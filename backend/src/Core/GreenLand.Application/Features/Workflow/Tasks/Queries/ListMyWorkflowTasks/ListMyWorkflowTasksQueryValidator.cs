using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Tasks.Queries.ListMyWorkflowTasks;

public sealed class ListMyWorkflowTasksQueryValidator : AbstractValidator<ListMyWorkflowTasksQuery>
{
    public ListMyWorkflowTasksQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
