using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;

namespace GreenLand.Application.Features.Emr.Patients.Queries.SearchPatients;

/// <summary>
/// Patient search across every identifier the searcher may hold (spec §13). Full cross-context
/// clinical search (spec §97) lands once more clinical contexts exist to search across (see
/// PHASE_1_BLUEPRINT.md §4).
/// </summary>
public sealed record SearchPatientsQuery(string? Search, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<PatientSearchResultDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:read";
}
