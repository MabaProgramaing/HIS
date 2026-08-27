using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Queries.ListClinicalNotesForPatient;

public sealed record ListClinicalNotesForPatientQuery(
    Guid PatientId, ClinicalNoteType? NoteType, ClinicalNoteStatus? Status, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<ClinicalNoteSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:read";
}
