using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Committees.Commands.RecordCommitteeDecision;

public sealed record RecordCommitteeDecisionCommand(
    Guid CommitteeMeetingId,
    string CaseReferenceType,
    Guid CaseReferenceId,
    string DecisionSummary,
    CommitteeDecisionOutcome DecisionOutcome,
    Guid RecordedByEmployeeId) : ICommand<Result<Guid>>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:committees:write";

    Guid IRequireCallerAsApprover.ApproverId => RecordedByEmployeeId;
}
