using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Adt.Commands.DischargeAdmission;

public sealed record DischargeAdmissionCommand(Guid AdmissionId, EncounterDispositionType Disposition)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:adt:write";
}

public sealed record PlanAdmissionDischargeCommand(Guid AdmissionId, DateTimeOffset PlannedDischargeAt)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:adt:write";
}

public sealed record CancelAdmissionCommand(Guid AdmissionId, string Reason)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:adt:write";
}
