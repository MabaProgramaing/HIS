using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Queries.ListClinicalNoteTemplates;

public sealed record ListClinicalNoteTemplatesQuery(ClinicalNoteType? NoteType)
    : IQuery<Result<IReadOnlyList<ClinicalNoteTemplateDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-note-templates:read";
}
