using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.SubmitExpenseClaim;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Expenses;

public sealed record EssSubmitMyExpenseClaimCommand(Guid Id) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssSubmitMyExpenseClaimCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork)
    : IRequestHandler<EssSubmitMyExpenseClaimCommand, Result>
{
    public async Task<Result> Handle(EssSubmitMyExpenseClaimCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure(employeeResult.FirstError);

        var claim = await unitOfWork.Repository<ExpenseClaim>().GetByIdAsync(request.Id, cancellationToken);

        if (claim is null)
            return Result.Failure(Error.NotFound("ExpenseClaim.NotFound", $"Expense claim '{request.Id}' was not found."));

        if (claim.EmployeeId != employeeResult.Value.Id)
            return Result.Failure(Error.Forbidden("Ess.NotYourClaim", "You can only submit your own expense claims."));

        return await new SubmitExpenseClaimCommandHandler(unitOfWork).Handle(new SubmitExpenseClaimCommand(request.Id), cancellationToken);
    }
}
