using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;

namespace GreenLand.Application.Features.Emr.Patients.Queries.SearchPatients;

/// <summary>
/// Demographics-only search for Phase 2 — full cross-context clinical search (spec §97) lands
/// once more clinical contexts exist to search across (see PHASE_1_BLUEPRINT.md §4).
/// </summary>
public sealed record SearchPatientsQuery(string? Search, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<PatientDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:read";
}
