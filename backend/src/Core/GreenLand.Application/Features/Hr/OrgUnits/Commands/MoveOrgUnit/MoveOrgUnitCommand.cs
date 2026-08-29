using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.MoveOrgUnit;

/// <summary>A null or today-or-past <paramref name="EffectiveDate"/> moves the unit immediately, exactly
/// as before; a future date instead schedules it -- <c>OrgUnit.ParentId</c> stays unchanged until
/// <c>ApplyScheduledOrgUnitMovesJob</c> applies it once that date arrives (P1 gap-analysis finding:
/// "future-dated policy changes may be prepared in advance but become active only at the configured
/// effective time" applied to org structure, not just policies).</summary>
public sealed record MoveOrgUnitCommand(Guid Id, Guid? NewParentId, DateOnly? EffectiveDate = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:org-units:write";
}
