using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Vaccination.DTOs;

namespace GreenLand.Application.Features.Hr.Vaccination.Queries.ListVaccinationRecords;

public sealed record ListVaccinationRecordsQuery(Guid? EmployeeId = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<VaccinationRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:vaccinations:read";
}
