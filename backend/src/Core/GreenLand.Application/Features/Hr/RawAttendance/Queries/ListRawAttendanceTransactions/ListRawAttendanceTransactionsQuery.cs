using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.RawAttendance.DTOs;

namespace GreenLand.Application.Features.Hr.RawAttendance.Queries.ListRawAttendanceTransactions;

public sealed record ListRawAttendanceTransactionsQuery(Guid? EmployeeId, Guid? DeviceId, DateOnly DateFrom, DateOnly DateTo)
    : IQuery<Result<List<RawAttendanceTransactionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:read";
}
