using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.CreateClinicalNoteTemplate;

public sealed record CreateClinicalNoteTemplateCommand(
    string Name, ClinicalNoteType NoteType, bool RequiresCosignature, string? Specialty, string? Department,
    Guid? SpecialtyItemId = null, Guid? DepartmentItemId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-note-templates:write";
}
