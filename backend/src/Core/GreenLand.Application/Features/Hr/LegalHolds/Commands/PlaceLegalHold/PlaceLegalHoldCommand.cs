using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LegalHolds.Commands.PlaceLegalHold;

public sealed record PlaceLegalHoldCommand(Guid EmployeeId, string Reason, string? CaseReference)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:legal-holds:write";
}
