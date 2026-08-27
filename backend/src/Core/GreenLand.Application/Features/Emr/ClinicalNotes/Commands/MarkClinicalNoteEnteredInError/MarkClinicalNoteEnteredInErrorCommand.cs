using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.MarkClinicalNoteEnteredInError;

public sealed record MarkClinicalNoteEnteredInErrorCommand(Guid Id, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:sign";
}
