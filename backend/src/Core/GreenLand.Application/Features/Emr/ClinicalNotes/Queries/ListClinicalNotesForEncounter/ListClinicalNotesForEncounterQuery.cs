using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Queries.ListClinicalNotesForEncounter;

public sealed record ListClinicalNotesForEncounterQuery(Guid EncounterId)
    : IQuery<Result<IReadOnlyList<ClinicalNoteSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:read";
}
