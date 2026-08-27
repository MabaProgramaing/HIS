using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Patients.Commands.RecordBreakGlassAccess;

/// <summary>
/// The audit/accountability half of break-glass access (spec §84) -- an explicit, always-audited
/// action a clinician takes when accessing a record outside their normal workflow. Does not
/// bypass any access-control gate (see PHASE_19_SECURITY_HARDENING_BLUEPRINT.md §3/§4 for why a
/// real gate isn't wired into the shared cross-module AuthorizationBehavior pipeline this phase).
/// </summary>
public sealed record RecordBreakGlassAccessCommand(Guid PatientId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:patients:break-glass";
}
