using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.ApproveShiftSwapRequest;

public sealed record ApproveShiftSwapRequestCommand(Guid Id, Guid DecidedByEmployeeId, string? Comments)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:shift-marketplace:write";

    Guid IRequireCallerAsApprover.ApproverId => DecidedByEmployeeId;
}
