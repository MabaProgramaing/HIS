using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.ReviseCompensationChangeRequest;

/// <summary>
/// The real "not a dead end" path a <see cref="Domain.Entities.Hr.CompensationRequestStatus.ReturnedForModification"/>
/// request needs -- also usable on a plain Draft request to edit its terms before first submission.
/// Resets the request back to Draft; the caller must then call <c>SubmitCompensationChangeRequestCommand</c>
/// again, which starts a brand-new <c>WorkflowInstance</c>.
/// </summary>
public sealed record ReviseCompensationChangeRequestCommand(
    Guid Id, decimal ProposedSalary, DateOnly EffectiveDate, string? Justification, decimal? PerformanceScore, decimal? DepartmentBudgetAmount)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:compensation:write";
}
