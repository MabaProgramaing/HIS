using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievanceInvestigationNotes;

public sealed record ListGrievanceInvestigationNotesQuery(Guid GrievanceId)
    : IQuery<Result<List<GrievanceInvestigationNoteDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:grievances:read";
}
