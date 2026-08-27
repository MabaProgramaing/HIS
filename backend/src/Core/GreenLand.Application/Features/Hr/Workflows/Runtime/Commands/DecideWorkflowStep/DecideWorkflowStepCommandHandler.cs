using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.DecideWorkflowStep;

public sealed class DecideWorkflowStepCommandHandler(ICurrentEmployeeResolver employeeResolver, IWorkflowRuntime workflowRuntime, IUnitOfWork unitOfWork)
    : IRequestHandler<DecideWorkflowStepCommand, Result<WorkflowDecisionOutcome>>
{
    public async Task<Result<WorkflowDecisionOutcome>> Handle(DecideWorkflowStepCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<WorkflowDecisionOutcome>(employeeResult.FirstError);

        var result = await workflowRuntime.DecideAsync(
            request.WorkflowInstanceId, employeeResult.Value.Id, request.Decision, request.Comments, cancellationToken);

        if (result.IsSuccess)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return result;
    }
}
