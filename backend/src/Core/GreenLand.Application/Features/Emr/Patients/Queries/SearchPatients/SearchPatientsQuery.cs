using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Patients.Queries.SearchPatients;

/// <summary>
/// Patient search across every identifier the searcher may hold (spec §13). Full cross-context
/// clinical search (spec §97) lands once more clinical contexts exist to search across (see
/// PHASE_1_BLUEPRINT.md §4).
/// </summary>
public sealed record SearchPatientsQuery(
    string? Search,
    Guid? AfterId,
    int PageSize = 20,
    // ---- Clinical filters: "who has this problem", not "who is called this" -------------------
    //
    // DiagnosisDefinitionId is the one to reach for. It matches on the coded definition a problem
    // or diagnosis was recorded against, so it finds every patient with that condition regardless of
    // how the clinician phrased it. ConditionSearch is the fallback for the records that predate
    // coding, and it says so by being second.
    Guid? DiagnosisDefinitionId = null,
    string? ConditionSearch = null,
    EncounterType? EncounterType = null,
    Guid? DepartmentItemId = null,
    bool AdmittedOnly = false,
    DateOnly? SeenSince = null)
    : IQuery<Result<CursorPagedResult<PatientSearchResultDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:read";

    /// <summary>Whether anything beyond the identifier search was asked for.</summary>
    public bool HasClinicalFilter =>
        DiagnosisDefinitionId is not null
        || !string.IsNullOrWhiteSpace(ConditionSearch)
        || EncounterType is not null
        || DepartmentItemId is not null
        || AdmittedOnly
        || SeenSince is not null;
}
