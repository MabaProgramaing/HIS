using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.DelegateWorkflowApprovals;

public sealed class DelegateWorkflowApprovalsCommandHandler(ICurrentEmployeeResolver employeeResolver, IWorkflowRuntime workflowRuntime)
    : IRequestHandler<DelegateWorkflowApprovalsCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(DelegateWorkflowApprovalsCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<Guid>(employeeResult.FirstError);

        return await workflowRuntime.DelegateAsync(
            employeeResult.Value.Id, request.DelegateEmployeeId, request.StartDate, request.EndDate, request.Reason, cancellationToken);
    }
}
