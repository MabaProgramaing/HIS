using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AcknowledgeDisciplinaryAction;

/// <summary>
/// Records the employee's acknowledgement of an issued disciplinary action.
///
/// <para>
/// <b>There is no name parameter any more (HIS-189).</b> It used to take
/// <c>string AcknowledgedBy</c> — the signatory's name, typed by whoever called the endpoint, validated
/// only as non-empty and at most 200 characters. Two facts decided what replaced it, both read from the
/// code rather than assumed: this route is gated on <c>hr:disciplinary:write</c>, which only the Employee
/// Relations role holds and no employee-facing one, and <b>no client calls it at all</b> — so the caller is
/// HR transcribing a signature, not the employee signing.
/// </para>
///
/// <para>
/// So the two facts are recorded separately: <b>who signed</b> is derived from the case's own employee, the
/// only person who can acknowledge it, and <b>who recorded it</b> is the authenticated caller. Neither is
/// supplied by the request, which is why the request carries nothing but the action.
/// </para>
/// </summary>
public sealed record AcknowledgeDisciplinaryActionCommand(Guid ActionId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:disciplinary:write";

    public string EntityName => "DisciplinaryAction";

    public string? EntityId => ActionId.ToString();
}
