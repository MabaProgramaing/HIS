using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Queries.ListLeaveBalances;

public sealed class ListLeaveBalancesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLeaveBalancesQuery, Result<IReadOnlyList<LeaveBalanceDto>>>
{
    public async Task<Result<IReadOnlyList<LeaveBalanceDto>>> Handle(ListLeaveBalancesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LeaveBalances.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(b => b.EmployeeId == request.EmployeeId);

        if (request.LeaveTypeId is not null)
            query = query.Where(b => b.LeaveTypeId == request.LeaveTypeId);

        if (request.PolicyYear is not null)
            query = query.Where(b => b.PolicyYear == request.PolicyYear);

        var balances = await (
            from b in query
            join e in dbContext.Employees.AsNoTracking() on b.EmployeeId equals e.Id
            join lt in dbContext.LeaveTypes.AsNoTracking() on b.LeaveTypeId equals lt.Id
            orderby lt.Name
            select new LeaveBalanceDto(
                b.Id, b.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, b.LeaveTypeId, lt.Name, lt.ArabicName, b.PolicyYear,
                b.OpeningBalance, b.AccruedToDate, b.AdjustedToDate, b.ReservedToDate, b.ConsumedToDate,
                b.ExpiredToDate, b.EncashedToDate, b.RemainingBalance))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<LeaveBalanceDto>>(balances);
    }
}
