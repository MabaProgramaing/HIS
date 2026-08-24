using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Absences.Commands.EscalateAbsence;

public sealed record EscalateAbsenceCommand(Guid AbsenceRecordId, Guid EscalatedBy, string? Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:absences:write";
}
