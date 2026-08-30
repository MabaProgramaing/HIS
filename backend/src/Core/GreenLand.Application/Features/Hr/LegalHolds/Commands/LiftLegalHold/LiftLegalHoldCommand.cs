using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LegalHolds.Commands.LiftLegalHold;

public sealed record LiftLegalHoldCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:legal-holds:write";
}
