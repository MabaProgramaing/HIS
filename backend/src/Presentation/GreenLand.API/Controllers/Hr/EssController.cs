using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.Ess.Attendance;
using GreenLand.Application.Features.Hr.Ess.Benefits;
using GreenLand.Application.Features.Hr.Ess.Contracts;
using GreenLand.Application.Features.Hr.Ess.Credentials;
using GreenLand.Application.Features.Hr.Ess.Documents;
using GreenLand.Application.Features.Hr.Ess.Expenses;
using GreenLand.Application.Features.Hr.Ess.Goals;
using GreenLand.Application.Features.Hr.Ess.Letters;
using GreenLand.Application.Features.Hr.Ess.Loans;
using GreenLand.Application.Features.Hr.Ess.Lookups;
using GreenLand.Application.Features.Hr.Ess.Overtime;
using GreenLand.Application.Features.Hr.Ess.Payslips;
using GreenLand.Application.Features.Hr.Ess.Preferences;
using GreenLand.Application.Features.Hr.EmployeePreferences.DTOs;
using GreenLand.Application.Features.Hr.Ess.Performance;
using GreenLand.Application.Features.Hr.Ess.Profile;
using GreenLand.Application.Features.Hr.Ess.Resignation;
using GreenLand.Application.Features.Hr.Ess.Roster;
using GreenLand.Application.Features.Hr.Ess.ServiceDesk;
using GreenLand.Application.Features.Hr.Ess.ShiftSwap;
using GreenLand.Application.Features.Hr.Ess.Surveys;
using GreenLand.Application.Features.Hr.Ess.Training;
using GreenLand.Application.Features.Hr.Surveys.Commands.SubmitSurveyResponse;
using EssLeave = GreenLand.Application.Features.Hr.Ess.Leave;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>
/// Employee Self-Service (spec §90). Every action resolves "which employee is this?" itself, server-side,
/// from the authenticated caller via <c>ICurrentEmployeeResolver</c> -- no action here ever accepts a
/// client-supplied employeeId. Gated by the single <c>hr:ess:access</c> permission (the "Employee"
/// baseline role); each underlying data area's own, stricter permission (e.g. <c>hr:leave-requests:read</c>)
/// is never re-checked, since the wrapped handlers are composed directly rather than re-dispatched.
/// Notifications (spec §90's last item) are deliberately not exposed here -- the Notification Engine's
/// self-service inbox (spec §102) has its own dedicated <c>NotificationsController</c> instead, gated by
/// the same <c>hr:ess:access</c> permission.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/ess")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EssController(ISender sender) : ControllerBase
{
    // ---- Profile / Contact Info ----

    public sealed record UpdateContactInfoRequest(
        string? PhoneNumber, string? MobileNumber, string? PersonalEmail, string? WorkEmail, string? AddressLine, string? City, string? Country);

    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssGetMyProfileQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Scheduling Preferences (spec §162) ----

    public sealed record SubmitPreferencesRequest(
        List<Guid> PreferredShiftIds, List<UnavailabilityPeriodDto> UnavailablePeriods, List<DayOfWeek> PreferredDaysOff, Guid? PreferredOrgUnitId);

    [HttpGet("preferences")]
    public async Task<IActionResult> GetMyPreferences(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssGetMyPreferencesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("preferences")]
    public async Task<IActionResult> SubmitMyPreferences([FromBody] SubmitPreferencesRequest request, CancellationToken cancellationToken)
    {
        var command = new EssSubmitMyPreferencesCommand(
            request.PreferredShiftIds, request.UnavailablePeriods, request.PreferredDaysOff, request.PreferredOrgUnitId);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Reference-data lookups (for ESS forms -- e.g. leave type/cost center pickers) ----

    [HttpGet("lookups/leave-types")]
    public async Task<IActionResult> ListLeaveTypes(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListLeaveTypesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Spec 162's preference form needs both catalogs, and it submits ids -- see
    /// <see cref="EssListSchedulingOptionsQuery"/> for why they are scoped to the caller's own facility.</summary>
    [HttpGet("lookups/scheduling-options")]
    public async Task<IActionResult> ListSchedulingOptions(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListSchedulingOptionsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("lookups/cost-centers")]
    public async Task<IActionResult> ListCostCenters(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListCostCentersQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("profile/contact-info")]
    public async Task<IActionResult> UpdateContactInfo([FromBody] UpdateContactInfoRequest request, CancellationToken cancellationToken)
    {
        var command = new EssUpdateMyContactInfoCommand(
            request.PhoneNumber, request.MobileNumber, request.PersonalEmail, request.WorkEmail, request.AddressLine, request.City, request.Country);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Documents / Contracts ----

    [HttpGet("documents")]
    public async Task<IActionResult> ListDocuments(
        [FromQuery] DocumentType? documentType, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyDocumentsQuery(documentType, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("contracts")]
    public async Task<IActionResult> ListContracts([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyContractsQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Attendance / Attendance Corrections ----

    public sealed record AttendanceCorrectionRequest(
        DateOnly AttendanceDate, AttendanceAdjustmentType AdjustmentType,
        DateTimeOffset? RequestedCheckInAt, DateTimeOffset? RequestedCheckOutAt, string Reason);

    [HttpGet("attendance")]
    public async Task<IActionResult> ListAttendance(
        [FromQuery] DateOnly dateFrom, [FromQuery] DateOnly dateTo, [FromQuery] bool exceptionsOnly = false, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyAttendanceQuery(dateFrom, dateTo, exceptionsOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("attendance/corrections")]
    public async Task<IActionResult> SubmitAttendanceCorrection([FromBody] AttendanceCorrectionRequest request, CancellationToken cancellationToken)
    {
        var command = new EssSubmitAttendanceCorrectionCommand(
            request.AttendanceDate, request.AdjustmentType, request.RequestedCheckInAt, request.RequestedCheckOutAt, request.Reason);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("attendance/corrections")]
    public async Task<IActionResult> ListAttendanceCorrections(
        [FromQuery] AttendanceAdjustmentStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyAttendanceCorrectionsQuery(status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Resignation ----

    public sealed record ResignationRequestBody(DateOnly RequestedLastWorkingDate, string? Reason);

    [HttpPost("resignation-requests")]
    public async Task<IActionResult> SubmitResignationRequest([FromBody] ResignationRequestBody request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssSubmitResignationRequestCommand(request.RequestedLastWorkingDate, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("resignation-requests")]
    public async Task<IActionResult> ListResignationRequests(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListMyResignationRequestsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Roster / Open Shifts / Shift Swap ----

    [HttpGet("roster/periods")]
    public async Task<IActionResult> ListRosterPeriods(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListMyRosterPeriodsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("roster/periods/{rosterPeriodId:guid}/entries")]
    public async Task<IActionResult> ListMyRosterEntries(Guid rosterPeriodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListMyRosterEntriesQuery(rosterPeriodId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("roster/periods/{rosterPeriodId:guid}/open-shifts")]
    public async Task<IActionResult> ListOpenShifts(Guid rosterPeriodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListOpenShiftsQuery(rosterPeriodId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record CreateShiftSwapRequestBody(Guid RequesterEntryId, Guid TargetEmployeeId, Guid TargetEntryId, string? Reason);

    public sealed record ClaimOpenShiftRequest(string? Reason);

    [HttpPost("shift-swap-requests")]
    public async Task<IActionResult> CreateShiftSwapRequest([FromBody] CreateShiftSwapRequestBody request, CancellationToken cancellationToken)
    {
        var command = new EssCreateShiftSwapRequestCommand(request.RequesterEntryId, request.TargetEmployeeId, request.TargetEntryId, request.Reason);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("open-shifts/{rosterEntryId:guid}/claim")]
    public async Task<IActionResult> ClaimOpenShift(Guid rosterEntryId, [FromBody] ClaimOpenShiftRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssClaimOpenShiftCommand(rosterEntryId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("shift-swap-requests")]
    public async Task<IActionResult> ListMyShiftSwapRequests([FromQuery] ShiftSwapStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListMyShiftSwapRequestsQuery(status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("shift-swap-requests/{id:guid}/cancel")]
    public async Task<IActionResult> CancelMyShiftSwapRequest(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssCancelMyShiftSwapRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Leave ----

    public sealed record CreateLeaveRequestBody(
        Guid LeaveTypeId, DateOnly StartDate, DateOnly EndDate, bool IsHalfDay, string? Reason, Guid? AttachmentDocumentId);

    public sealed record CancelLeaveRequestBody(string? Reason);

    [HttpGet("leave-balances")]
    public async Task<IActionResult> ListMyLeaveBalances(
        [FromQuery] Guid? leaveTypeId, [FromQuery] int? policyYear, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssLeave.EssListMyLeaveBalanceQuery(leaveTypeId, policyYear), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("leave-requests")]
    public async Task<IActionResult> CreateLeaveRequest([FromBody] CreateLeaveRequestBody request, CancellationToken cancellationToken)
    {
        var command = new EssLeave.EssCreateMyLeaveRequestCommand(
            request.LeaveTypeId, request.StartDate, request.EndDate, request.IsHalfDay, request.Reason, request.AttachmentDocumentId);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("leave-requests")]
    public async Task<IActionResult> ListMyLeaveRequests(
        [FromQuery] LeaveRequestStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssLeave.EssListMyLeaveRequestsQuery(status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("leave-requests/{id:guid}/cancel")]
    public async Task<IActionResult> CancelLeaveRequest(Guid id, [FromBody] CancelLeaveRequestBody request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssLeave.EssCancelMyLeaveRequestCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Overtime ----

    public sealed record CreateOvertimeRequestBody(OvertimeType Type, DateOnly OvertimeDate, decimal RequestedHours, string? Reason);

    [HttpPost("overtime-requests")]
    public async Task<IActionResult> CreateOvertimeRequest([FromBody] CreateOvertimeRequestBody request, CancellationToken cancellationToken)
    {
        var command = new EssCreateMyOvertimeRequestCommand(request.Type, request.OvertimeDate, request.RequestedHours, request.Reason);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("overtime-requests")]
    public async Task<IActionResult> ListMyOvertimeRequests([FromQuery] OvertimeStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListMyOvertimeRequestsQuery(status), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Payslips / Benefits / Loans ----

    [HttpGet("payslips")]
    public async Task<IActionResult> ListMyPayslips([FromQuery] Guid? payrollRunId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListMyPayslipsQuery(payrollRunId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("benefits")]
    public async Task<IActionResult> ListMyBenefits([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyBenefitsQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("dependents")]
    public async Task<IActionResult> ListMyDependents(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssListMyDependentsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("loans")]
    public async Task<IActionResult> ListMyLoans([FromQuery] LoanStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyLoansQuery(status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Expenses ----

    public sealed record CreateExpenseClaimRequest(string Currency, Guid? CostCenterId);

    public sealed record AddExpenseClaimLineRequest(ExpenseCategory Category, decimal Amount, string Currency, string? Description);

    [HttpPost("expense-claims")]
    public async Task<IActionResult> CreateExpenseClaim([FromBody] CreateExpenseClaimRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssCreateMyExpenseClaimCommand(request.Currency, request.CostCenterId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("expense-claims/{expenseClaimId:guid}/lines")]
    public async Task<IActionResult> AddExpenseClaimLine(Guid expenseClaimId, [FromBody] AddExpenseClaimLineRequest request, CancellationToken cancellationToken)
    {
        var command = new EssAddMyExpenseClaimLineCommand(expenseClaimId, request.Category, request.Amount, request.Currency, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("expense-claims/{id:guid}/submit")]
    public async Task<IActionResult> SubmitExpenseClaim(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssSubmitMyExpenseClaimCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("expense-claims")]
    public async Task<IActionResult> ListMyExpenseClaims(
        [FromQuery] ExpenseClaimStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyExpenseClaimsQuery(status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Training / Credentials / Goals / Performance / Letters ----

    [HttpGet("training")]
    public async Task<IActionResult> ListMyTraining(
        [FromQuery] TrainingEnrollmentStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyTrainingQuery(status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("credentials")]
    public async Task<IActionResult> ListMyCredentials([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyCredentialsQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("goals")]
    public async Task<IActionResult> ListMyGoals(
        [FromQuery] Guid? cycleId, [FromQuery] PerformanceGoalStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyGoalsQuery(cycleId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("performance-reviews")]
    public async Task<IActionResult> ListMyPerformanceReviews(
        [FromQuery] Guid? cycleId, [FromQuery] PerformanceReviewStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyPerformanceReviewsQuery(cycleId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SelfAssessmentRequest(
        decimal SelfGoalsScore, decimal SelfCompetenciesScore, decimal SelfBehaviorScore, decimal SelfAttendanceScore, string? SelfComments);

    [HttpPut("performance-reviews/{id:guid}/self-assessment")]
    public async Task<IActionResult> SubmitMyPerformanceReviewSelfAssessment(Guid id, [FromBody] SelfAssessmentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new EssSubmitMyPerformanceReviewSelfAssessmentCommand(
                id, request.SelfGoalsScore, request.SelfCompetenciesScore, request.SelfBehaviorScore, request.SelfAttendanceScore, request.SelfComments),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("letters")]
    public async Task<IActionResult> ListMyLetters([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyLettersQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Surveys ----

    public sealed record SubmitSurveyResponseRequest(IReadOnlyList<SubmitSurveyAnswerInput> Answers);

    [HttpGet("surveys")]
    public async Task<IActionResult> ListActiveSurveys([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListActiveSurveysQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("surveys/{surveyId:guid}")]
    public async Task<IActionResult> GetSurveyById(Guid surveyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssGetSurveyByIdQuery(surveyId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("surveys/{surveyId:guid}/responses")]
    public async Task<IActionResult> SubmitSurveyResponse(Guid surveyId, [FromBody] SubmitSurveyResponseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssSubmitSurveyResponseCommand(surveyId, request.Answers), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- HR Requests (Service Desk) ----

    public sealed record SubmitTicketRequest(TicketCategory Category, TicketPriority Priority, string Subject, string Description);

    public sealed record AddTicketCommentRequest(string Body);

    [HttpPost("tickets")]
    public async Task<IActionResult> SubmitTicket([FromBody] SubmitTicketRequest request, CancellationToken cancellationToken)
    {
        var command = new EssSubmitTicketCommand(request.Category, request.Priority, request.Subject, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("tickets")]
    public async Task<IActionResult> ListMyTickets(
        [FromQuery] TicketStatus? status, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EssListMyTicketsQuery(status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("tickets/{id:guid}")]
    public async Task<IActionResult> GetMyTicketById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssGetMyTicketByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("tickets/{ticketId:guid}/comments")]
    public async Task<IActionResult> AddMyTicketComment(Guid ticketId, [FromBody] AddTicketCommentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EssAddMyTicketCommentCommand(ticketId, request.Body), cancellationToken);
        return result.ToActionResult(this);
    }
}
