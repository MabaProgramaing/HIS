using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.ReassignWorkflowStep;

public sealed class ReassignWorkflowStepCommandHandler(IWorkflowRuntime workflowRuntime)
    : IRequestHandler<ReassignWorkflowStepCommand, Result<Guid>>
{
    public Task<Result<Guid>> Handle(ReassignWorkflowStepCommand request, CancellationToken cancellationToken) =>
        workflowRuntime.ReassignStepAsync(request.WorkflowStepInstanceId, request.NewApproverEmployeeId, request.Reason, cancellationToken);
}
