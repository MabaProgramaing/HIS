using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Vaccination.DTOs;

namespace GreenLand.Application.Features.Hr.Vaccination.Queries.GetExpiringVaccinations;

/// <summary>Vaccination doses whose <see cref="Domain.Entities.Hr.VaccinationRecord.BoosterDueDate"/> falls within the next <see cref="DaysAhead"/> days -- the direct analog of <c>GetExpiringCredentialsQuery</c>'s real, callable expiry-engine pattern.</summary>
public sealed record GetExpiringVaccinationsQuery(int DaysAhead = 90, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<VaccinationRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:vaccinations:read";
}
