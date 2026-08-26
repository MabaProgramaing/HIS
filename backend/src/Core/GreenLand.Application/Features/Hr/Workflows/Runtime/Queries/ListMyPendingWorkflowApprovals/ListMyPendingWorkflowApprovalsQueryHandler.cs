using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Queries.ListMyPendingWorkflowApprovals;

public sealed class ListMyPendingWorkflowApprovalsQueryHandler(ICurrentEmployeeResolver employeeResolver, IWorkflowRuntime workflowRuntime)
    : IRequestHandler<ListMyPendingWorkflowApprovalsQuery, Result<List<PendingWorkflowApprovalDto>>>
{
    public async Task<Result<List<PendingWorkflowApprovalDto>>> Handle(ListMyPendingWorkflowApprovalsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<List<PendingWorkflowApprovalDto>>(employeeResult.FirstError);

        return await workflowRuntime.ListPendingApprovalsAsync(employeeResult.Value.Id, cancellationToken);
    }
}
