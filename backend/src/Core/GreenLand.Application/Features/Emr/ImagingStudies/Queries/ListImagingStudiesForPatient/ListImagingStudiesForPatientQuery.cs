using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ImagingStudies.DTOs;

namespace GreenLand.Application.Features.Emr.ImagingStudies.Queries.ListImagingStudiesForPatient;

public sealed record ListImagingStudiesForPatientQuery(Guid PatientId, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<ImagingStudyDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:imaging:read";
}
