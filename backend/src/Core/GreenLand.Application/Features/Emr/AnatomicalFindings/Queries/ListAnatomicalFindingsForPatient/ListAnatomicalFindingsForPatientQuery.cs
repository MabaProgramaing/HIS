using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.AnatomicalFindings.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Queries.ListAnatomicalFindingsForPatient;

public sealed record ListAnatomicalFindingsForPatientQuery(Guid PatientId, Guid? AnatomicalStructureId, FindingClinicalStatus? ClinicalStatus)
    : IQuery<Result<IReadOnlyList<AnatomicalFindingDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:anatomical-findings:read";
}
