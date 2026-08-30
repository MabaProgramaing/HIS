using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingClearance;

/// <summary>
/// Completes one <see cref="GreenLand.Domain.Entities.Hr.OffboardingClearance"/> row. <paramref name="AcknowledgeOutstandingBalance"/>
/// only matters for the LoanSettlement area (see the handler) -- HR explicitly acknowledging the loan will
/// instead be deducted from the Final Settlement, rather than requiring the balance to already be zero.
/// </summary>
public sealed record CompleteOffboardingClearanceCommand(Guid ClearanceId, string CompletedBy, string? Notes, bool AcknowledgeOutstandingBalance)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "OffboardingClearance";

    public string? EntityId => ClearanceId.ToString();
}
