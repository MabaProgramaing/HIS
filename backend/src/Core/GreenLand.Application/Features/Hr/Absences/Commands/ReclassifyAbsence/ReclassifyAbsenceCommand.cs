using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Absences.Commands.ReclassifyAbsence;

public sealed record ReclassifyAbsenceCommand(Guid AbsenceRecordId, AbsenceType AbsenceType, Guid? LeaveRequestId, string? Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:absences:write";
}
