using GreenLand.Application.Features.Hr.OnCall.DTOs;
using GreenLand.Application.Features.Hr.WorkloadAssessments;

namespace GreenLand.Application.Features.Hr.WorkforceOperations.DTOs;

public sealed record WorkforceOperationsUnresolvedPunchDto(
    Guid EmployeeId, string EmployeeName, Guid OrgUnitId, string OrgUnitName, bool HasMissingPunch, bool IsAbsent);

/// <summary>P2 gap-analysis finding (spec §86): today's coverage, on-call, and unresolved-punch data each
/// exist as real, separate features with no single view combining them for a shift supervisor / ops manager.
/// This is a live "right now" read across all three -- no new data, no persistence, just one query instead
/// of three separate screens.</summary>
public sealed record WorkforceOperationsDashboardDto(
    DateOnly AsOfDate,
    IReadOnlyList<StaffingCoverageRowDto> Coverage,
    IReadOnlyList<OnCallAssignmentDto> ActiveOnCall,
    IReadOnlyList<WorkforceOperationsUnresolvedPunchDto> UnresolvedPunchesToday);
