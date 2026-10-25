using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Patient billing: the service price list, the charges a visit runs up, and invoicing and taking payment
/// for them through the ordinary sales-invoice and customer-payment machinery.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PatientBillingController(ISender sender) : ControllerBase
{
    [HttpGet("services")]
    public async Task<IActionResult> ListServices(
        [FromQuery] string? search, [FromQuery] BillableServiceCategory? category, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
        => (await sender.Send(new ListBillableServicesQuery(search, category, includeInactive), cancellationToken)).ToActionResult(this);

    [HttpPost("services")]
    public async Task<IActionResult> CreateService(CreateBillableServiceCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("services/{id:guid}")]
    public async Task<IActionResult> UpdateService(Guid id, [FromBody] UpdateBillableServiceRequest request, CancellationToken cancellationToken)
        => (await sender.Send(
            new UpdateBillableServiceCommand(
                id, request.NameEn, request.NameAr, request.Category, request.Price, request.DepartmentItemId, request.RevenueAccountId,
                request.OrderableKind, request.OrderableDefinitionId),
            cancellationToken)).ToActionResult(this);

    [HttpPut("services/{id:guid}/active")]
    public async Task<IActionResult> SetServiceActive(Guid id, [FromBody] SetBillableServiceActiveRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetBillableServiceActiveCommand(id, request.IsActive), cancellationToken)).ToActionResult(this);

    [HttpGet("patients/{patientId:guid}")]
    public async Task<IActionResult> GetPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new GetPatientBillingQuery(patientId), cancellationToken)).ToActionResult(this);

    [HttpPost("patients/{patientId:guid}/charges")]
    public async Task<IActionResult> AddCharge(Guid patientId, [FromBody] AddPatientChargeRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new AddPatientChargeCommand(patientId, request.BillableServiceId, request.Quantity, request.EncounterId), cancellationToken))
            .ToActionResult(this);

    [HttpPut("charges/{id:guid}/void")]
    public async Task<IActionResult> VoidCharge(Guid id, [FromBody] VoidPatientChargeRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new VoidPatientChargeCommand(id, request.ReasonItemId), cancellationToken)).ToActionResult(this);

    [HttpPost("patients/{patientId:guid}/invoices")]
    public async Task<IActionResult> Invoice(Guid patientId, [FromBody] InvoicePatientChargesRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new InvoicePatientChargesCommand(patientId, request.ChargeIds, request.Post), cancellationToken)).ToActionResult(this);

    [HttpPost("patients/{patientId:guid}/payments")]
    public async Task<IActionResult> Pay(Guid patientId, [FromBody] RecordPatientPaymentRequest request, CancellationToken cancellationToken)
        => (await sender.Send(
            new RecordPatientPaymentCommand(patientId, request.SalesInvoiceId, request.Amount, request.CashAccountId, request.Reference),
            cancellationToken)).ToActionResult(this);

    /// <summary>Every patient's charges, newest first -- the billing office's worklist (e.g. medication waiting for a price).</summary>
    [HttpGet("charges")]
    public async Task<IActionResult> ListCharges(
        [FromQuery] Guid? patientId, [FromQuery] PatientChargeStatus? status, [FromQuery] BillableServiceCategory? category,
        [FromQuery] bool creditDueOnly, CancellationToken cancellationToken)
        => (await sender.Send(new ListPatientChargesQuery(patientId, status, category, creditDueOnly), cancellationToken)).ToActionResult(this);

    /// <summary>The price list and tax code dispensed medication is billed with.</summary>
    [HttpGet("charge-policy")]
    public async Task<IActionResult> GetChargePolicy(CancellationToken cancellationToken)
        => (await sender.Send(new GetPatientChargePolicyQuery(), cancellationToken)).ToActionResult(this);

    [HttpPut("charge-policy")]
    public async Task<IActionResult> SetChargePolicy(SetPatientChargePolicyCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    /// <summary>One credit note for the medication returned after the invoice and not yet credited.</summary>
    [HttpPost("invoices/{salesInvoiceId:guid}/credit-returns")]
    public async Task<IActionResult> CreditReturns(Guid salesInvoiceId, CancellationToken cancellationToken)
        => (await sender.Send(new CreditReturnedPatientChargesCommand(salesInvoiceId), cancellationToken)).ToActionResult(this);
}

public sealed record UpdateBillableServiceRequest(
    string NameEn, string? NameAr, BillableServiceCategory Category, decimal Price, Guid? DepartmentItemId, Guid? RevenueAccountId,
    BillableOrderableKind? OrderableKind = null, Guid? OrderableDefinitionId = null);

public sealed record SetBillableServiceActiveRequest(bool IsActive);

public sealed record AddPatientChargeRequest(Guid BillableServiceId, decimal Quantity = 1, Guid? EncounterId = null);

public sealed record VoidPatientChargeRequest(Guid ReasonItemId);

public sealed record InvoicePatientChargesRequest(IReadOnlyList<Guid> ChargeIds, bool Post = true);

public sealed record RecordPatientPaymentRequest(Guid SalesInvoiceId, decimal Amount, Guid CashAccountId, string? Reference = null);
