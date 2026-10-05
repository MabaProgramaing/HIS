using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.HighAlert;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// High-alert and look-alike governance (spec §21; HIS-086): which medicines are confusable with
/// which, how each is written where that has been approved, what a facility asks for before one
/// leaves the counter, and every time somebody went without it.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/high-alert")]
public sealed class PharmacyHighAlertController(ISender sender) : ControllerBase
{
    [HttpGet("policies")]
    public async Task<IActionResult> Policies([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetHighAlertPoliciesQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("policies")]
    public async Task<IActionResult> SavePolicy(SaveHighAlertPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("lasa-groups")]
    public async Task<IActionResult> LasaGroups(
        [FromQuery] Guid? facilityId, [FromQuery] bool approvedOnly, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LasaGroupsQuery(facilityId, approvedOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("lasa-groups")]
    public async Task<IActionResult> SaveLasaGroup(SaveLasaGroupCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Signs off a group, which is what lets its tall-man spellings reach a screen.</summary>
    [HttpPost("lasa-groups/{id:guid}/approve")]
    public async Task<IActionResult> ApproveLasaGroup(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveLasaGroupCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Retires a group: its advisories and tall-man spellings stop from today; the record stays.</summary>
    [HttpPost("lasa-groups/{id:guid}/retire")]
    public async Task<IActionResult> RetireLasaGroup(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RetireLasaGroupCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The look-alike advisories for a page of search results: how to write each, and what it is confusable with.</summary>
    [HttpPost("lasa-advisories")]
    public async Task<IActionResult> LasaAdvisories(LasaAdvisoriesQuery query, CancellationToken cancellationToken)
    {
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Every control that was required and not performed (spec §21).</summary>
    [HttpGet("overrides")]
    public async Task<IActionResult> Overrides(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] HighAlertMedicationClass? medicationClass,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new HighAlertOverrideReportQuery(from, to, pharmacyLocationId, medicationClass), cancellationToken);
        return result.ToActionResult(this);
    }
}
