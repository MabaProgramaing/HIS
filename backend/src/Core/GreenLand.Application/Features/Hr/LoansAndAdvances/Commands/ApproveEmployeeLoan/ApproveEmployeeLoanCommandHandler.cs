using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.ApproveEmployeeLoan;

public sealed class ApproveEmployeeLoanCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApproveEmployeeLoanCommand, Result>
{
    public async Task<Result> Handle(ApproveEmployeeLoanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmployeeLoan>();
        var loan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (loan is null)
            return Result.Failure(Error.NotFound("EmployeeLoan.NotFound", $"Loan '{request.Id}' was not found."));

        if (loan.Status != LoanStatus.PendingApproval)
            return Result.Failure(Error.Conflict("EmployeeLoan.NotPendingApproval", "Only a pending loan can be approved."));

        var approver = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken);

        if (approver is null)
            return Result.Failure(Error.Validation("EmployeeLoan.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == loan.EmployeeId)
            return Result.Failure(Error.Forbidden("EmployeeLoan.CannotApproveOwnRequest", "You cannot approve your own loan request."));

        loan.Approve($"{approver.Name.FirstName} {approver.Name.LastName}", dateTimeProvider.UtcNow);

        repository.Update(loan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
