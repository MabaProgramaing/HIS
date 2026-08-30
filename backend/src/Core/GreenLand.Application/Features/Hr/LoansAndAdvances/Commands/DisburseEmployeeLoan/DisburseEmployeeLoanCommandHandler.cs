using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.DisburseEmployeeLoan;

public sealed class DisburseEmployeeLoanCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<DisburseEmployeeLoanCommand, Result>
{
    public async Task<Result> Handle(DisburseEmployeeLoanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmployeeLoan>();
        var loan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (loan is null)
            return Result.Failure(Error.NotFound("EmployeeLoan.NotFound", $"Loan '{request.Id}' was not found."));

        if (loan.Status != LoanStatus.Approved)
            return Result.Failure(Error.Conflict("EmployeeLoan.NotApproved", "Only an approved loan can be disbursed."));

        loan.Disburse(dateTimeProvider.UtcNow);

        repository.Update(loan);

        await LoanLedgerPoster.PostAsync(
            unitOfWork, loan, LoanLedgerEntryType.Disbursed, loan.TotalRepayable, DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date),
            "EmployeeLoan", loan.Id, null, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
