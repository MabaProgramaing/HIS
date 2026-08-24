using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollBankPayments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Queries.ListPayrollBankPaymentLines;

public sealed class ListPayrollBankPaymentLinesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayrollBankPaymentLinesQuery, Result<List<PayrollBankPaymentLineDto>>>
{
    public async Task<Result<List<PayrollBankPaymentLineDto>>> Handle(ListPayrollBankPaymentLinesQuery request, CancellationToken cancellationToken)
    {
        var lines = await (
            from l in dbContext.PayrollBankPaymentLines.AsNoTracking()
            where l.PayrollBankBatchId == request.PayrollBankBatchId
            join e in dbContext.Employees.AsNoTracking() on l.EmployeeId equals e.Id
            orderby e.Name.FirstName
            select new PayrollBankPaymentLineDto(
                l.Id, l.PayrollBankBatchId, l.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, l.Amount, l.BankAccountNumberSnapshot,
                l.Status.ToString(), l.RejectionReason))
            .ToListAsync(cancellationToken);

        return Result.Success(lines);
    }
}
