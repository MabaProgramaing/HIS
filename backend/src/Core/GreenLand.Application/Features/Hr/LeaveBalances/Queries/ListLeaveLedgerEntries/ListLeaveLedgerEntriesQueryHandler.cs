using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Queries.ListLeaveLedgerEntries;

public sealed class ListLeaveLedgerEntriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLeaveLedgerEntriesQuery, Result<List<LeaveLedgerEntryDto>>>
{
    public async Task<Result<List<LeaveLedgerEntryDto>>> Handle(ListLeaveLedgerEntriesQuery request, CancellationToken cancellationToken)
    {
        var entries = await dbContext.LeaveLedgerEntries.AsNoTracking()
            .Where(e => e.EmployeeId == request.EmployeeId && e.LeaveTypeId == request.LeaveTypeId && e.PolicyYear == request.PolicyYear)
            .OrderBy(e => e.CreatedAt)
            .Select(e => new LeaveLedgerEntryDto(
                e.Id, e.EmployeeId, e.LeaveTypeId, e.PolicyYear, e.EntryType.ToString(), e.Amount, e.EffectiveDate,
                e.ReferenceType, e.ReferenceId, e.Notes, e.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(entries);
    }
}
