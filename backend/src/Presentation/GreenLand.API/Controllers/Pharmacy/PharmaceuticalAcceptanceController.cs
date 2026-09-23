using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Pharmaceutical acceptance of received medication lots (spec §11; HIS-077). Receiving and its
/// quality inspection stay Inventory's; this is the pharmacy's own gate on top, and nothing here
/// changes a quantity except a rejection, which asks Inventory to quarantine the lot.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/acceptance")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmaceuticalAcceptanceController(ISender sender) : ControllerBase
{
    /// <summary>Lots awaiting a pharmacist, oldest first; <c>pendingOnly=false</c> shows decided ones too.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? goodsReceiptId,
        [FromQuery] bool pendingOnly = true,
        [FromQuery] int limit = 200,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new PharmaceuticalAcceptancesQuery(warehouseId, goodsReceiptId, pendingOnly, limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Accept or reject one received lot, recording what was actually checked.</summary>
    [HttpPost("{id:guid}/decision")]
    public async Task<IActionResult> Decide(Guid id, [FromBody] AcceptanceDecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordPharmaceuticalAcceptanceCommand(
                id,
                request.Accept,
                request.ManufacturerApproved,
                request.ColdChainEvidenceSeen,
                request.CertificateOfAnalysisSeen,
                request.LotAndExpiryLegible,
                request.RejectionReasonItemId,
                request.Comments),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The acceptance policy in force for a facility (its own row, the enterprise row, or the built-in default).</summary>
    [HttpGet("policy")]
    public async Task<IActionResult> Policy([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPharmaceuticalAcceptancePolicyQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets that policy.</summary>
    [HttpPut("policy")]
    public async Task<IActionResult> SavePolicy([FromBody] AcceptancePolicyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SavePharmaceuticalAcceptancePolicyCommand(
                request.FacilityId, request.Scope, request.RequireColdChainEvidence, request.RequireCertificateOfAnalysis),
            cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record AcceptanceDecisionRequest(
        bool Accept,
        bool ManufacturerApproved,
        bool ColdChainEvidenceSeen,
        bool CertificateOfAnalysisSeen,
        bool LotAndExpiryLegible,
        Guid? RejectionReasonItemId = null,
        string? Comments = null);

    public sealed record AcceptancePolicyRequest(
        Guid? FacilityId,
        PharmaceuticalAcceptanceScope Scope,
        bool RequireColdChainEvidence,
        bool RequireCertificateOfAnalysis);
}
