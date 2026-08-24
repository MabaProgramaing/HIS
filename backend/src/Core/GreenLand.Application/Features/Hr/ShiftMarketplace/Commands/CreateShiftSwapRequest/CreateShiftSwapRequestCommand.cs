using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CreateShiftSwapRequest;

public sealed record CreateShiftSwapRequestCommand(
    ShiftSwapType Type, Guid RequesterEmployeeId, Guid RequesterEntryId, Guid TargetEmployeeId, Guid? TargetEntryId, string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:shift-marketplace:write";
}
