using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Stewardship;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Antimicrobial stewardship (spec §23; HIS-089): the rounds worklist, the courses behind it, the
/// utilization dashboard, and the policy that decides which antimicrobials need approval.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/stewardship")]
public sealed class PharmacyStewardshipController(ISender sender) : ControllerBase
{
    /// <summary>The rounds list: active courses with what is due, overdue or worth asking about today.</summary>
    [HttpGet("worklist")]
    public async Task<IActionResult> Worklist(
        [FromQuery] Guid? wardId, [FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StewardshipWorklistQuery(wardId, facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Days of therapy per 1000 patient-days, restricted share, authorization turnaround and intervention acceptance.</summary>
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(
        [FromQuery] int days, [FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StewardshipDashboardQuery(days <= 0 ? 30 : days, facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records or updates the clinical context of an antimicrobial order.</summary>
    [HttpPost("courses")]
    public async Task<IActionResult> RecordCourse(RecordAntimicrobialCourseCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Stops a course with the reason the programme counts.</summary>
    [HttpPost("courses/{id:guid}/stop")]
    public async Task<IActionResult> StopCourse(Guid id, StopCourseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new StopAntimicrobialCourseCommand(id, request.Reason, request.StopDate), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("policy")]
    public async Task<IActionResult> Policy([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AntimicrobialPolicyQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("policy")]
    public async Task<IActionResult> SavePolicy(SaveAntimicrobialPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Links a medicine to the oral form of the same agent, which is what makes an IV-to-oral switch askable.</summary>
    [HttpPut("oral-equivalent")]
    public async Task<IActionResult> LinkOralEquivalent(LinkOralEquivalentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record StopCourseRequest(GreenLand.Domain.Entities.Pharmacy.AntimicrobialStopReason Reason, DateOnly? StopDate);
}
