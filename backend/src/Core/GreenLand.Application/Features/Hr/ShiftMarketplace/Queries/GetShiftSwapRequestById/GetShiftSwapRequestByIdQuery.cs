using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ShiftMarketplace.DTOs;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Queries.GetShiftSwapRequestById;

public sealed record GetShiftSwapRequestByIdQuery(Guid Id) : IQuery<Result<ShiftSwapRequestDto>>, IRequirePermission
{
    public string PermissionCode => "hr:shift-marketplace:read";
}
