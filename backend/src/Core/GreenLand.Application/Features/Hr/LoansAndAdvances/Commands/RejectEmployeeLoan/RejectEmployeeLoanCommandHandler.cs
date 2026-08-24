using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.RejectEmployeeLoan;

public sealed class RejectEmployeeLoanCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<RejectEmployeeLoanCommand, Result>
{
    public async Task<Result> Handle(RejectEmployeeLoanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmployeeLoan>();
        var loan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (loan is null)
            return Result.Failure(Error.NotFound("EmployeeLoan.NotFound", $"Loan '{request.Id}' was not found."));

        if (loan.Status != LoanStatus.PendingApproval)
            return Result.Failure(Error.Conflict("EmployeeLoan.NotPendingApproval", "Only a pending loan can be rejected."));

        loan.Reject(request.Reason);

        repository.Update(loan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
