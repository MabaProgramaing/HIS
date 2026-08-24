using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.MarkExpenseClaimReimbursed;

public sealed class MarkExpenseClaimReimbursedCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MarkExpenseClaimReimbursedCommand, Result>
{
    public async Task<Result> Handle(MarkExpenseClaimReimbursedCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExpenseClaim>();
        var claim = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (claim is null)
            return Result.Failure(Error.NotFound("ExpenseClaim.NotFound", $"Expense claim '{request.Id}' was not found."));

        if (claim.Status != ExpenseClaimStatus.Approved)
            return Result.Failure(Error.Conflict("ExpenseClaim.NotApproved", "Only an approved claim can be marked reimbursed."));

        if (claim.ReimbursementStatus == ExpenseReimbursementStatus.Reimbursed)
            return Result.Failure(Error.Conflict("ExpenseClaim.AlreadyReimbursed", "This claim has already been reimbursed."));

        claim.MarkReimbursed(dateTimeProvider.UtcNow);

        repository.Update(claim);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
