using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.SubmitExpenseClaim;

public sealed class SubmitExpenseClaimCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SubmitExpenseClaimCommand, Result>
{
    public async Task<Result> Handle(SubmitExpenseClaimCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExpenseClaim>();
        var claim = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (claim is null)
            return Result.Failure(Error.NotFound("ExpenseClaim.NotFound", $"Expense claim '{request.Id}' was not found."));

        if (claim.Status != ExpenseClaimStatus.Draft)
            return Result.Failure(Error.Conflict("ExpenseClaim.NotDraft", "Only a draft claim can be submitted for approval."));

        if (claim.TotalAmount <= 0)
            return Result.Failure(Error.Validation("ExpenseClaim.NoLines", "A claim with no expense lines cannot be submitted."));

        claim.SubmitForApproval();

        repository.Update(claim);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
