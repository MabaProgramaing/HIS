using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.ReassignWorkflowStep;

public sealed class ReassignWorkflowStepCommandHandler(IWorkflowRuntime workflowRuntime, IUnitOfWork unitOfWork)
    : IRequestHandler<ReassignWorkflowStepCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReassignWorkflowStepCommand request, CancellationToken cancellationToken)
    {
        var result = await workflowRuntime.ReassignStepAsync(request.WorkflowStepInstanceId, request.NewApproverEmployeeId, request.Reason, cancellationToken);

        if (result.IsSuccess)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return result;
    }
}
