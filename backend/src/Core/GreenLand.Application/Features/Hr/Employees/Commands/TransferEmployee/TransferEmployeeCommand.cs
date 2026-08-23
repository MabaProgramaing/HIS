using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Employees.Commands.TransferEmployee;

public sealed record TransferEmployeeCommand(
    Guid Id,
    Guid NewPositionId,
    Guid? NewManagerId,
    decimal Fte,
    DateOnly EffectiveDate,
    string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:employees:write";
}
