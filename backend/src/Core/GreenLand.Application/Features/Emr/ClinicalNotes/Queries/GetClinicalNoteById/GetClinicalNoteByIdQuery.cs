using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Queries.GetClinicalNoteById;

public sealed record GetClinicalNoteByIdQuery(Guid Id) : IQuery<Result<ClinicalNoteDto>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:read";
}
