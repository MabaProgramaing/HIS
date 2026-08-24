using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollAccounting.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollJournalLines;

public sealed class ListPayrollJournalLinesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayrollJournalLinesQuery, Result<List<PayrollJournalLineDto>>>
{
    public async Task<Result<List<PayrollJournalLineDto>>> Handle(ListPayrollJournalLinesQuery request, CancellationToken cancellationToken)
    {
        var lines = await dbContext.PayrollJournalLines.AsNoTracking()
            .Where(l => l.PayrollJournalEntryId == request.PayrollJournalEntryId)
            .OrderByDescending(l => l.DebitAmount)
            .Select(l => new PayrollJournalLineDto(l.Id, l.PayrollJournalEntryId, l.AccountCode, l.AccountName, l.DebitAmount, l.CreditAmount, l.EmployeeId, l.PayrollComponentId))
            .ToListAsync(cancellationToken);

        return Result.Success(lines);
    }
}
