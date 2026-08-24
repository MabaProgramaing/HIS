using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CreateClinicalNoteDraft;

public sealed record CreateClinicalNoteDraftCommand(
    Guid PatientId,
    Guid EncounterId,
    ClinicalNoteType NoteType,
    string Title,
    string NoteText,
    Guid? TemplateVersionId,
    string? StructuredDataJson) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:write";
}
