using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CancelShiftSwapRequest;

public sealed record CancelShiftSwapRequestCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:shift-marketplace:write";
}
