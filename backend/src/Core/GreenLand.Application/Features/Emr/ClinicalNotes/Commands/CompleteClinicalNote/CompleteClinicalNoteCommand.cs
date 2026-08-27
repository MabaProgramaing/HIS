using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CompleteClinicalNote;

public sealed record CompleteClinicalNoteCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:write";
}
