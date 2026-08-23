using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.PublishClinicalNoteTemplateVersion;

public sealed record PublishClinicalNoteTemplateVersionCommand(Guid ClinicalNoteTemplateId, string FieldDefinitionsJson)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-note-templates:write";
}
