using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.UpdateClinicalNoteDraft;

public sealed record UpdateClinicalNoteDraftCommand(Guid Id, string Title, string NoteText, string? StructuredDataJson)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:write";
}
