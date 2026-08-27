using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.SignClinicalNote;

public sealed record SignClinicalNoteCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:sign";
}
