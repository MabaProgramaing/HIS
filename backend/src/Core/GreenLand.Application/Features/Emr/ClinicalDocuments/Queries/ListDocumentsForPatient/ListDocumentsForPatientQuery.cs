using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalDocuments.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.Queries.ListDocumentsForPatient;

public sealed record ListDocumentsForPatientQuery(Guid PatientId, ClinicalDocumentType? DocumentType, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<ClinicalDocumentDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:documents:read";
}
