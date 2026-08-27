using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.CarePlans.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.CarePlans.Queries.ListCarePlansForPatient;

public sealed record ListCarePlansForPatientQuery(Guid PatientId, CarePlanStatus? Status, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<CarePlanDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:care-plans:read";
}
