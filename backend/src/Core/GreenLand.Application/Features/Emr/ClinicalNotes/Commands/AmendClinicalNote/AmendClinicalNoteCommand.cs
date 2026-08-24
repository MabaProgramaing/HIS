using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.AmendClinicalNote;

public sealed record AmendClinicalNoteCommand(Guid ClinicalNoteId, ClinicalNoteAmendmentType AmendmentType, string AmendedText, string Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:write";
}
