using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;

namespace GreenLand.Application.Features.Hr.Training.Queries.GetExpiringMandatoryTrainings;

/// <summary>
/// The training-side analogue of Phase 4's Credential Expiry Engine (spec §71): active, mandatory
/// courses with a <c>ValidityMonths</c> renewal window, whose most recent completed enrollment for a
/// given employee expires within the next <see cref="DaysAhead"/> days. daysAhead is caller-supplied so
/// the frontend can offer the same threshold buckets the Credential Expiry Engine already offers.
/// </summary>
public sealed record GetExpiringMandatoryTrainingsQuery(int DaysAhead = 90, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ExpiringMandatoryTrainingDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:training:read";
}
