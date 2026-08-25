using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Employees.Commands.TransferEmployee;

/// <summary>
/// <see cref="ChangeType"/> classifies the transfer per spec §78 (Department/Facility/Unit/Location
/// Transfer, Temporary Assignment, Secondment, Acting Assignment, Functional Transfer) -- optional and
/// defaulting to null so existing callers that don't classify it keep working unchanged.
/// </summary>
public sealed record TransferEmployeeCommand(
    Guid Id,
    Guid NewPositionId,
    Guid? NewManagerId,
    decimal Fte,
    DateOnly EffectiveDate,
    string? Reason,
    AssignmentChangeType? ChangeType = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:employees:write";
}
