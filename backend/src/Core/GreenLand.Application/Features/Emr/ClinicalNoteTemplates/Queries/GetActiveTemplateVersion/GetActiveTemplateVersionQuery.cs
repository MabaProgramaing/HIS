using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.DTOs;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Queries.GetActiveTemplateVersion;

public sealed record GetActiveTemplateVersionQuery(Guid ClinicalNoteTemplateId)
    : IQuery<Result<ClinicalNoteTemplateVersionDto>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-note-templates:read";
}
