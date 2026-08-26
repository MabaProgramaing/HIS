using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.EvaluateSlaBreaches;

/// <summary>Admin-triggered counterpart to the scheduled <c>WorkflowEscalationNotificationJob</c> Hangfire
/// recurring job -- both call the exact same <see cref="WorkflowEscalationNotifier.NotifyEscalatedStepsAsync"/>
/// so the manual trigger never silently sends fewer notifications than the automatic one.</summary>
public sealed class EvaluateSlaBreachesCommandHandler(
    IWorkflowRuntime workflowRuntime, IUnitOfWork unitOfWork, IApplicationDbContext dbContext,
    INotificationService notificationService, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<EvaluateSlaBreachesCommand, Result<List<Guid>>>
{
    public async Task<Result<List<Guid>>> Handle(EvaluateSlaBreachesCommand request, CancellationToken cancellationToken)
    {
        var escalated = await workflowRuntime.EvaluateSlaBreachesAsync(cancellationToken);

        if (escalated.Count > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await WorkflowEscalationNotifier.NotifyEscalatedStepsAsync(
                escalated, workflowRuntime, dbContext, notificationService, dateTimeProvider, cancellationToken);
        }

        return Result.Success(escalated.ToList());
    }
}
