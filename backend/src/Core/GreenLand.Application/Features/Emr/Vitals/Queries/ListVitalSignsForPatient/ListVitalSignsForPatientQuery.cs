using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Vitals.DTOs;

namespace GreenLand.Application.Features.Emr.Vitals.Queries.ListVitalSignsForPatient;

public sealed record ListVitalSignsForPatientQuery(Guid PatientId, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<VitalSignsDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:vitals:read";
}
