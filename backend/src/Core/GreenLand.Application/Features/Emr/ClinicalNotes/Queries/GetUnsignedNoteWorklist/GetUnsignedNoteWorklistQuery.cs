using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNotes.DTOs;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Queries.GetUnsignedNoteWorklist;

public sealed record GetUnsignedNoteWorklistQuery : IQuery<Result<IReadOnlyList<UnsignedNoteWorklistItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:clinical-notes:read";
}
