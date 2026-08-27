using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Consultations.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Consultations.Queries.ListConsultationsForPatient;

public sealed record ListConsultationsForPatientQuery(Guid PatientId, ConsultationStatus? Status, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<ConsultationDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:consultations:read";
}
