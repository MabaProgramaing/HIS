using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LoansAndAdvances.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.GetEmployeeLoanById;

public sealed class GetEmployeeLoanByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEmployeeLoanByIdQuery, Result<EmployeeLoanDto>>
{
    public async Task<Result<EmployeeLoanDto>> Handle(GetEmployeeLoanByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from l in dbContext.EmployeeLoans.AsNoTracking()
            where l.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on l.EmployeeId equals e.Id
            select new EmployeeLoanDto(
                l.Id, l.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, l.LoanType.ToString(),
                l.Principal, l.InterestRate, l.NumberOfInstallments, l.TotalRepayable, l.MonthlyInstallment,
                l.StartDate, l.Balance, l.Status.ToString(), l.Reason, l.ApprovedBy, l.ApprovedAt,
                l.DisbursedAt, l.RejectionReason, l.CancellationReason, l.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<EmployeeLoanDto>(Error.NotFound("EmployeeLoan.NotFound", $"Loan '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
