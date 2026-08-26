using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.RevokeWorkflowDelegation;

public sealed class RevokeWorkflowDelegationCommandHandler(ICurrentEmployeeResolver employeeResolver, IWorkflowRuntime workflowRuntime)
    : IRequestHandler<RevokeWorkflowDelegationCommand, Result>
{
    public async Task<Result> Handle(RevokeWorkflowDelegationCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure(employeeResult.FirstError);

        return await workflowRuntime.RevokeDelegationAsync(request.DelegationId, employeeResult.Value.Id, cancellationToken);
    }
}
