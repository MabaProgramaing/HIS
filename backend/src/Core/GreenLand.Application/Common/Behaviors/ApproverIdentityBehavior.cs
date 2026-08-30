using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// Closes the client-supplied-ApproverId spoofing gap: for any request implementing
/// <see cref="IRequireCallerAsApprover"/>, the declared ApproverId must equal the authenticated caller's
/// own linked employee -- otherwise a user holding only the command's plain write permission could submit
/// another employee's id and have the system record that person as the one who approved or rejected a
/// payroll run, requisition, privilege request, expense claim, attendance adjustment, compensation change,
/// leave request, overtime request, loan, or insurance enrollment.
/// </summary>
public sealed class ApproverIdentityBehavior<TRequest, TResponse>(ICurrentEmployeeResolver employeeResolver)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not IRequireCallerAsApprover approval)
            return await next(cancellationToken);

        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return ResultFactory.CreateFailure<TResponse>(employeeResult.FirstError);

        if (approval.ApproverId != employeeResult.Value.Id)
        {
            return ResultFactory.CreateFailure<TResponse>(Error.Forbidden(
                "Approval.ApproverMustBeCaller",
                "The approver must be your own employee identity -- you cannot record a decision on someone else's behalf."));
        }

        return await next(cancellationToken);
    }
}
