using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Notifications.Queries.ListMyWorkflowNotifications;

public sealed class ListMyWorkflowNotificationsQueryValidator : AbstractValidator<ListMyWorkflowNotificationsQuery>
{
    public ListMyWorkflowNotificationsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
