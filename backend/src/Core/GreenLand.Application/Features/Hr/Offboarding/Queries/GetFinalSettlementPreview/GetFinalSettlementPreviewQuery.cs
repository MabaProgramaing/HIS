using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.GetFinalSettlementPreview;

/// <summary>Read-only preview of <see cref="FinalSettlementCalculator"/>'s output for a case -- no
/// <see cref="GreenLand.Domain.Entities.Hr.PayrollRun"/> is created; HR uses this to review the amounts
/// before running <c>CalculateFinalSettlementCommand</c>, which computes the exact same numbers.</summary>
public sealed record GetFinalSettlementPreviewQuery(Guid CaseId) : IQuery<Result<FinalSettlementResultDto>>, IRequirePermission
{
    public string PermissionCode => "hr:offboarding:read";
}
