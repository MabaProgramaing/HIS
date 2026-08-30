using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Probation.Commands.RecordProbationReview;

/// <summary>
/// Records one checkpoint review against a <see cref="ProbationRecord"/>. When <see cref="Outcome"/> is
/// supplied, this is also the decision point (spec §20's "Final Decision") -- see the handler for how
/// each outcome updates the record, and how <see cref="ProbationOutcome.TerminateEmployment"/> cascades
/// into the same employee/position effects as <c>SetEmployeeStatusCommand</c>.
/// </summary>
public sealed record RecordProbationReviewCommand(
    Guid RecordId,
    ProbationReviewType ReviewType,
    DateOnly ReviewDate,
    Guid ReviewerId,
    int? Rating,
    string? Notes,
    ProbationOutcome? Outcome,
    DateOnly? NewEndDate) : ICommand<Result<Guid>>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:probation:write";

    Guid IRequireCallerAsApprover.ApproverId => ReviewerId;
}
