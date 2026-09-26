using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ApproveDisciplinaryActionByHr;

/// <summary>
/// HR sign-off on a proposed disciplinary action.
///
/// <para>
/// <b>There is no approver parameter, and that is the fix (HIS-179).</b> This command used to take
/// <c>string ApprovedBy</c> — the approver's name, straight off the wire, with a validator that asked only
/// for non-empty and ≤200 characters. The handler passed it through to the entity unchanged, so any caller
/// holding <c>hr:disciplinary:write</c> could record any person as having signed off a disciplinary action.
/// The handler now assigns the approver from <c>ICurrentUserService</c>.
/// </para>
///
/// <para>
/// <b>Why not <c>IRequireCallerAsApprover</c>, which exists and would have worked.</b> That marker has
/// <c>ApproverIdentityBehavior</c> compare a wire-supplied <c>ApproverId</c> against the caller's employee
/// record, and it is the right answer for the twelve commands already shaped that way. But a validated
/// client-supplied actor is still a client-supplied actor, and the check lives in a pipeline that direct
/// <c>Handle()</c> callers bypass by design (its own doc comment names them). <b>Removing the field removes
/// the failure mode</b> instead of guarding it, and there is nothing left for a caller to disagree with.
/// </para>
/// </summary>
public sealed record ApproveDisciplinaryActionByHrCommand(Guid ActionId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryAction";

    public string? EntityId => ActionId.ToString();
}
