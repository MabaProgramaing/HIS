using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.Mss.Approvals;
using GreenLand.Application.Features.Hr.Mss.Attendance;
using GreenLand.Application.Features.Hr.Mss.Compensation;
using GreenLand.Application.Features.Hr.Mss.Credentials;
using GreenLand.Application.Features.Hr.Mss.Documents;
using GreenLand.Application.Features.Hr.Mss.Goals;
using GreenLand.Application.Features.Hr.Mss.Performance;
using GreenLand.Application.Features.Hr.Mss.Probation;
using GreenLand.Application.Features.Hr.Mss.Profile;
using GreenLand.Application.Features.Hr.Mss.Requisitions;
using GreenLand.Application.Features.Hr.Mss.Roster;
using GreenLand.Application.Features.Hr.Mss.Training;
using GreenLand.Application.Features.Hr.Mss.WorkforceCosting;
using GreenLand.Application.Features.Hr.Mss.WorkforcePlanning;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>
/// Manager Self-Service (spec §91). "Team" is always the caller's direct reports, one level
/// (<see cref="Employee.CurrentManagerId"/> equals the caller's own resolved employee id) -- see
/// <c>ICurrentEmployeeResolver.ResolveManagerTeamAsync</c>. Every approval action additionally
/// re-verifies the specific target request actually belongs to a direct report before acting.
/// Gated by the single <c>hr:mss:access</c> permission (the "Manager" baseline role).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/mss")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class MssController(ISender sender) : ControllerBase
{
    // ---- Team Profile / Attendance / Roster ----

    [HttpGet("team/profile")]
    public async Task<IActionResult> GetTeamProfile(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssGetTeamProfileQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/attendance")]
    public async Task<IActionResult> ListTeamAttendance(
        [FromQuery] DateOnly dateFrom, [FromQuery] DateOnly dateTo, [FromQuery] bool exceptionsOnly = false, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MssListTeamAttendanceQuery(dateFrom, dateTo, exceptionsOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/roster/periods")]
    public async Task<IActionResult> ListTeamRosterPeriods(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssListTeamRosterPeriodsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/roster/periods/{rosterPeriodId:guid}/entries")]
    public async Task<IActionResult> ListTeamRosterEntries(Guid rosterPeriodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssListTeamRosterEntriesQuery(rosterPeriodId), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Leave Approval ----

    public sealed record DecisionRequest(string? Comments);

    public sealed record RejectLeaveRequestBody(string Reason);

    [HttpGet("approvals/leave")]
    public async Task<IActionResult> ListPendingLeaveApprovals(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssListPendingLeaveApprovalsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("approvals/leave/{id:guid}/approve")]
    public async Task<IActionResult> ApproveLeaveRequest(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssApproveLeaveRequestCommand(id, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("approvals/leave/{id:guid}/reject")]
    public async Task<IActionResult> RejectLeaveRequest(Guid id, [FromBody] RejectLeaveRequestBody request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssRejectLeaveRequestCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Attendance Correction Approval ----

    [HttpGet("approvals/attendance-corrections")]
    public async Task<IActionResult> ListPendingAttendanceCorrectionApprovals(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssListPendingAttendanceCorrectionApprovalsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("approvals/attendance-corrections/{id:guid}/approve")]
    public async Task<IActionResult> ApproveAttendanceCorrection(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssApproveAttendanceCorrectionCommand(id, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("approvals/attendance-corrections/{id:guid}/reject")]
    public async Task<IActionResult> RejectAttendanceCorrection(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssRejectAttendanceCorrectionCommand(id, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Overtime Approval ----

    [HttpGet("approvals/overtime")]
    public async Task<IActionResult> ListPendingOvertimeApprovals(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssListPendingOvertimeApprovalsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("approvals/overtime/{id:guid}/approve")]
    public async Task<IActionResult> ApproveOvertimeRequest(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssApproveOvertimeRequestCommand(id, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("approvals/overtime/{id:guid}/reject")]
    public async Task<IActionResult> RejectOvertimeRequest(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssRejectOvertimeRequestCommand(id, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Shift Swap Approval ----

    [HttpGet("approvals/shift-swap")]
    public async Task<IActionResult> ListPendingShiftSwapApprovals(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssListPendingShiftSwapApprovalsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("approvals/shift-swap/{id:guid}/approve")]
    public async Task<IActionResult> ApproveShiftSwapRequest(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssApproveShiftSwapRequestCommand(id, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("approvals/shift-swap/{id:guid}/reject")]
    public async Task<IActionResult> RejectShiftSwapRequest(Guid id, [FromBody] DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssRejectShiftSwapRequestCommand(id, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Team Documents / Probation / Performance / Goals ----

    [HttpGet("team/documents")]
    public async Task<IActionResult> ListTeamDocuments([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MssListTeamDocumentsQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/probation")]
    public async Task<IActionResult> ListTeamProbation([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MssListTeamProbationQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/performance-reviews")]
    public async Task<IActionResult> ListTeamPerformanceReviews([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MssListTeamPerformanceReviewsQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/goals")]
    public async Task<IActionResult> ListTeamGoals([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MssListTeamGoalsQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Training Compliance / Credential Expiry ----

    [HttpGet("team/training-compliance")]
    public async Task<IActionResult> GetTeamTrainingCompliance([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MssGetTeamTrainingComplianceQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/credential-expiry")]
    public async Task<IActionResult> GetTeamCredentialExpiry([FromQuery] int daysAhead = 90, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MssGetTeamCredentialExpiryQuery(daysAhead), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Headcount/Vacancies, Recruitment, Salary Review, Workforce Cost ----

    [HttpGet("team/headcount")]
    public async Task<IActionResult> GetTeamHeadcount([FromQuery] DateOnly periodStart, [FromQuery] DateOnly periodEnd, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssGetTeamHeadcountQuery(periodStart, periodEnd), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/requisitions")]
    public async Task<IActionResult> ListOpenRequisitions(
        [FromQuery] RequisitionStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MssListOpenRequisitionsQuery(status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/salary-reviews")]
    public async Task<IActionResult> ListPendingSalaryReviews([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MssListPendingSalaryReviewsQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("team/workforce-cost")]
    public async Task<IActionResult> GetTeamWorkforceCost([FromQuery] DateOnly periodStart, [FromQuery] DateOnly periodEnd, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MssGetTeamWorkforceCostQuery(periodStart, periodEnd), cancellationToken);
        return result.ToActionResult(this);
    }
}
