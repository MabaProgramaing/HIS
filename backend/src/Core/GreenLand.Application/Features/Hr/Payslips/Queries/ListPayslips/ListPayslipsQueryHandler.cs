using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Payslips.Queries.ListPayslips;

public sealed class ListPayslipsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayslipsQuery, Result<IReadOnlyList<PayslipDto>>>
{
    public async Task<Result<IReadOnlyList<PayslipDto>>> Handle(ListPayslipsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Payslips.AsNoTracking();

        if (request.PayrollRunId is not null)
            query = query.Where(p => p.PayrollRunId == request.PayrollRunId);

        if (request.EmployeeId is not null)
            query = query.Where(p => p.EmployeeId == request.EmployeeId);

        var payslips = await (
            from p in query
            join e in dbContext.Employees.AsNoTracking() on p.EmployeeId equals e.Id
            orderby e.Name.FirstName
            select new PayslipDto(
                p.Id, p.PayrollRunId, p.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, p.PositionId, p.BaseSalarySnapshot, p.Currency,
                p.GrossEarnings, p.TotalDeductions, p.TotalEmployerContributions, p.NetPay, p.YtdGrossEarnings, p.YtdTotalDeductions, p.YtdNetPay,
                p.Status.ToString(), p.VoidReason, p.ReverseReason))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PayslipDto>>(payslips);
    }
}
