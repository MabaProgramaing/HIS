using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances.DTOs;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Queries.ListLeaveLedgerEntries;

public sealed record ListLeaveLedgerEntriesQuery(Guid EmployeeId, Guid LeaveTypeId, int PolicyYear)
    : IQuery<Result<List<LeaveLedgerEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-balances:read";
}
