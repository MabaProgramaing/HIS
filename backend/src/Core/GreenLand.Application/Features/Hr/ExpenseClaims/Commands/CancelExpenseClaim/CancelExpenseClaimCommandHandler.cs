using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.CancelExpenseClaim;

public sealed class CancelExpenseClaimCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CancelExpenseClaimCommand, Result>
{
    public async Task<Result> Handle(CancelExpenseClaimCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExpenseClaim>();
        var claim = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (claim is null)
            return Result.Failure(Error.NotFound("ExpenseClaim.NotFound", $"Expense claim '{request.Id}' was not found."));

        if (claim.Status is not (ExpenseClaimStatus.Draft or ExpenseClaimStatus.Pending))
            return Result.Failure(Error.Conflict("ExpenseClaim.CannotCancel", "Only a draft or pending claim can be cancelled."));

        claim.Cancel(request.Reason);

        repository.Update(claim);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
