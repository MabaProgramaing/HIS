using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.RevokeWorkflowDelegation;

public sealed class RevokeWorkflowDelegationCommandHandler(ICurrentEmployeeResolver employeeResolver, IWorkflowRuntime workflowRuntime, IUnitOfWork unitOfWork)
    : IRequestHandler<RevokeWorkflowDelegationCommand, Result>
{
    public async Task<Result> Handle(RevokeWorkflowDelegationCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure(employeeResult.FirstError);

        var result = await workflowRuntime.RevokeDelegationAsync(request.DelegationId, employeeResult.Value.Id, cancellationToken);

        if (result.IsSuccess)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return result;
    }
}
