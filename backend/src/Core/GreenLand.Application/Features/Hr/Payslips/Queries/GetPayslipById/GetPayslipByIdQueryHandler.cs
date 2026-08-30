using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Payslips.Queries.GetPayslipById;

public sealed class GetPayslipByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPayslipByIdQuery, Result<PayslipDto>>
{
    public async Task<Result<PayslipDto>> Handle(GetPayslipByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from p in dbContext.Payslips.AsNoTracking()
            where p.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on p.EmployeeId equals e.Id
            select new PayslipDto(
                p.Id, p.PayrollRunId, p.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, p.PositionId, p.BaseSalarySnapshot, p.Currency,
                p.GrossEarnings, p.TotalDeductions, p.TotalEmployerContributions, p.NetPay, p.YtdGrossEarnings, p.YtdTotalDeductions, p.YtdNetPay,
                p.Status.ToString(), p.VoidReason, p.ReverseReason))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<PayslipDto>(Error.NotFound("Payslip.NotFound", $"Payslip '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
