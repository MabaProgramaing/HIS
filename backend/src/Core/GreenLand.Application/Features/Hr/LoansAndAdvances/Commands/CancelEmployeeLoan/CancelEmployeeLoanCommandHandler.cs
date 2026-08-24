using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.CancelEmployeeLoan;

public sealed class CancelEmployeeLoanCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CancelEmployeeLoanCommand, Result>
{
    public async Task<Result> Handle(CancelEmployeeLoanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmployeeLoan>();
        var loan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (loan is null)
            return Result.Failure(Error.NotFound("EmployeeLoan.NotFound", $"Loan '{request.Id}' was not found."));

        if (loan.Status is not (LoanStatus.PendingApproval or LoanStatus.Approved))
            return Result.Failure(Error.Conflict("EmployeeLoan.CannotCancel", "Only a pending or approved (not yet disbursed) loan can be cancelled."));

        loan.Cancel(request.Reason);

        repository.Update(loan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
