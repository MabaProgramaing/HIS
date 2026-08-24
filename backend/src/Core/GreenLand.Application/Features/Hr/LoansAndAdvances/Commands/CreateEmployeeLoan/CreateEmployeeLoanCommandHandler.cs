using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.CreateEmployeeLoan;

public sealed class CreateEmployeeLoanCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreateEmployeeLoanCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateEmployeeLoanCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var loan = EmployeeLoan.Create(
            request.EmployeeId, request.LoanType, request.Principal, request.InterestRate, request.NumberOfInstallments, request.StartDate, request.Reason);

        await unitOfWork.Repository<EmployeeLoan>().AddAsync(loan, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(loan.Id);
    }
}
