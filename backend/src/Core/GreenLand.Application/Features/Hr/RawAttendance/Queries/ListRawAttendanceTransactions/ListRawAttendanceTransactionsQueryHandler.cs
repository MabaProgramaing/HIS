using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.RawAttendance.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.RawAttendance.Queries.ListRawAttendanceTransactions;

public sealed class ListRawAttendanceTransactionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRawAttendanceTransactionsQuery, Result<List<RawAttendanceTransactionDto>>>
{
    public async Task<Result<List<RawAttendanceTransactionDto>>> Handle(ListRawAttendanceTransactionsQuery request, CancellationToken cancellationToken)
    {
        var fromUtc = new DateTimeOffset(request.DateFrom.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var toUtc = new DateTimeOffset(request.DateTo.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        var query = dbContext.RawAttendanceTransactions.AsNoTracking()
            .Where(t => t.PunchTimestamp >= fromUtc && t.PunchTimestamp < toUtc);

        if (request.EmployeeId is not null)
            query = query.Where(t => t.EmployeeId == request.EmployeeId);

        if (request.DeviceId is not null)
            query = query.Where(t => t.DeviceId == request.DeviceId);

        var items = await (
            from t in query
            join e in dbContext.Employees.AsNoTracking() on t.EmployeeId equals e.Id
            join d in dbContext.BiometricDevices.AsNoTracking() on t.DeviceId equals d.Id into devices
            from d in devices.DefaultIfEmpty()
            orderby t.PunchTimestamp descending
            select new RawAttendanceTransactionDto(
                t.Id, t.DeviceId, d != null ? d.Name : null, t.EmployeeId, e.Name.FirstName + " " + e.Name.LastName,
                t.PunchTimestamp, t.PunchType.ToString(), t.Source.ToString(), t.Location, t.ImportBatchId, t.ReceivedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
