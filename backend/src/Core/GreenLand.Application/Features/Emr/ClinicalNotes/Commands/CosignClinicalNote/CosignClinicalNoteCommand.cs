using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CosignClinicalNote;

public sealed record CosignClinicalNoteCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:sign";
}
