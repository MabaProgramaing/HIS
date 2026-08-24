using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalAlerts.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.Queries.ListClinicalAlertsForPatient;

public sealed record ListClinicalAlertsForPatientQuery(Guid PatientId, ClinicalAlertStatus? Status, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<ClinicalAlertDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:alerts:read";
}
