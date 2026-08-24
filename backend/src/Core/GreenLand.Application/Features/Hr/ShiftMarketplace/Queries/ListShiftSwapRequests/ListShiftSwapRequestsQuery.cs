using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ShiftMarketplace.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Queries.ListShiftSwapRequests;

public sealed record ListShiftSwapRequestsQuery(Guid? EmployeeId, ShiftSwapStatus? Status) : IQuery<Result<List<ShiftSwapRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:shift-marketplace:read";
}
