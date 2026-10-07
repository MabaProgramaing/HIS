using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.Insurance;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Health insurance: payers and their plans, patients' policies and approval numbers, and the claim
/// batches that bill each payer for its share.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/insurance")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class InsuranceController(ISender sender) : ControllerBase
{
    [HttpGet("payers")]
    public async Task<IActionResult> ListPayers([FromQuery] bool includeInactive, CancellationToken cancellationToken)
        => (await sender.Send(new ListInsurancePayersQuery(includeInactive), cancellationToken)).ToActionResult(this);

    [HttpPost("payers")]
    public async Task<IActionResult> CreatePayer(CreateInsurancePayerCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("payers/{id:guid}")]
    public async Task<IActionResult> UpdatePayer(Guid id, [FromBody] UpdateInsurancePayerRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new UpdateInsurancePayerCommand(id, request.NameEn, request.NameAr, request.Kind), cancellationToken)).ToActionResult(this);

    [HttpPut("payers/{id:guid}/active")]
    public async Task<IActionResult> SetPayerActive(Guid id, [FromBody] SetInsuranceActiveRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetInsurancePayerActiveCommand(id, request.IsActive), cancellationToken)).ToActionResult(this);

    [HttpPost("plans")]
    public async Task<IActionResult> CreatePlan(CreatePayerPlanCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("plans/{id:guid}")]
    public async Task<IActionResult> UpdatePlan(Guid id, [FromBody] UpdatePayerPlanRequest request, CancellationToken cancellationToken)
        => (await sender.Send(
            new UpdatePayerPlanCommand(id, request.NameEn, request.NameAr, request.VisitCopay, request.AnnualCap, request.Coverage),
            cancellationToken)).ToActionResult(this);

    [HttpPut("plans/{id:guid}/active")]
    public async Task<IActionResult> SetPlanActive(Guid id, [FromBody] SetInsuranceActiveRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetPayerPlanActiveCommand(id, request.IsActive), cancellationToken)).ToActionResult(this);

    [HttpPut("patients/{patientId:guid}/policy")]
    public async Task<IActionResult> SetPolicy(Guid patientId, [FromBody] SetPatientInsuranceRequest request, CancellationToken cancellationToken)
        => (await sender.Send(
            new SetPatientInsuranceCommand(patientId, request.PlanId, request.MemberNumber, request.ValidFrom, request.ValidTo),
            cancellationToken)).ToActionResult(this);

    [HttpDelete("patients/{patientId:guid}/policy")]
    public async Task<IActionResult> EndPolicy(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new EndPatientInsuranceCommand(patientId), cancellationToken)).ToActionResult(this);

    [HttpPut("charges/{chargeId:guid}/approval")]
    public async Task<IActionResult> SetApproval(Guid chargeId, [FromBody] SetChargeApprovalRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetChargeApprovalCommand(chargeId, request.ApprovalNumber), cancellationToken)).ToActionResult(this);

    [HttpGet("claims/unclaimed")]
    public async Task<IActionResult> Unclaimed(CancellationToken cancellationToken)
        => (await sender.Send(new ListUnclaimedSharesQuery(), cancellationToken)).ToActionResult(this);

    [HttpGet("claims")]
    public async Task<IActionResult> ListClaims([FromQuery] Guid? payerId, [FromQuery] InsuranceClaimBatchStatus? status, CancellationToken cancellationToken)
        => (await sender.Send(new ListClaimBatchesQuery(payerId, status), cancellationToken)).ToActionResult(this);

    [HttpGet("claims/{id:guid}")]
    public async Task<IActionResult> GetClaim(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new GetClaimBatchQuery(id), cancellationToken)).ToActionResult(this);

    [HttpPost("claims")]
    public async Task<IActionResult> CreateClaim(CreateClaimBatchCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpDelete("claims/{id:guid}")]
    public async Task<IActionResult> DeleteClaim(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new DeleteClaimBatchCommand(id), cancellationToken)).ToActionResult(this);

    [HttpDelete("claims/{id:guid}/lines/{chargeId:guid}")]
    public async Task<IActionResult> RemoveLine(Guid id, Guid chargeId, CancellationToken cancellationToken)
        => (await sender.Send(new RemoveClaimLineCommand(id, chargeId), cancellationToken)).ToActionResult(this);

    [HttpPost("claims/{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, [FromBody] SubmitClaimRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SubmitClaimBatchCommand(id, request.Post), cancellationToken)).ToActionResult(this);

    [HttpPost("claims/{id:guid}/settle")]
    public async Task<IActionResult> Settle(Guid id, [FromBody] SettleClaimRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SettleClaimBatchCommand(id, request.Rejections), cancellationToken)).ToActionResult(this);

    [HttpPost("claims/{id:guid}/payments")]
    public async Task<IActionResult> Pay(Guid id, [FromBody] RecordClaimPaymentRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new RecordClaimPaymentCommand(id, request.Amount, request.CashAccountId, request.Reference), cancellationToken))
            .ToActionResult(this);
}

public sealed record UpdateInsurancePayerRequest(string NameEn, string? NameAr, InsurancePayerKind Kind);

public sealed record SetInsuranceActiveRequest(bool IsActive);

public sealed record UpdatePayerPlanRequest(string NameEn, string? NameAr, decimal VisitCopay, decimal? AnnualCap, IReadOnlyList<CoverageInput> Coverage);

public sealed record SetPatientInsuranceRequest(Guid PlanId, string MemberNumber, DateOnly ValidFrom, DateOnly? ValidTo);

public sealed record SetChargeApprovalRequest(string? ApprovalNumber);

public sealed record SubmitClaimRequest(bool Post = true);

public sealed record SettleClaimRequest(IReadOnlyList<ClaimRejectionInput> Rejections);

public sealed record RecordClaimPaymentRequest(decimal Amount, Guid CashAccountId, string? Reference = null);
