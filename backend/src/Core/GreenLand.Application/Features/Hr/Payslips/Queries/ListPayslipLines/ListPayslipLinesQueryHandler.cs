using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Payslips.Queries.ListPayslipLines;

public sealed class ListPayslipLinesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayslipLinesQuery, Result<List<PayslipLineDto>>>
{
    public async Task<Result<List<PayslipLineDto>>> Handle(ListPayslipLinesQuery request, CancellationToken cancellationToken)
    {
        // ComponentType is a HasConversion<string>() column -- ordering by it in SQL would sort
        // alphabetically instead of Earning/Deduction/EmployerContribution order, so materialize first and
        // order client-side by the real enum value (the same fix already applied elsewhere in this build).
        var lines = await dbContext.PayslipLines.AsNoTracking()
            .Where(l => l.PayslipId == request.PayslipId)
            .ToListAsync(cancellationToken);

        var ordered = lines
            .OrderBy(l => l.ComponentType)
            .ThenBy(l => l.ComponentNameSnapshot)
            .Select(l => new PayslipLineDto(l.Id, l.PayslipId, l.PayrollComponentId, l.ComponentCodeSnapshot, l.ComponentNameSnapshot, l.ComponentType.ToString(), l.Amount))
            .ToList();

        return Result.Success(ordered);
    }
}
