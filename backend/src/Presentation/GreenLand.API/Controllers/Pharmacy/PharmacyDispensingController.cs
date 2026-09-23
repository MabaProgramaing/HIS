using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// The pharmacy worklist (spec §12, §13). Orders arrive here from the EMR through structured intake;
/// there is no endpoint to type a medication order into pharmacy directly.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/orders")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyOrdersController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Queue(
        [FromQuery] PharmacyOrderStatus? status,
        [FromQuery] OrderPriority? priority,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] Guid? patientId,
        [FromQuery] bool unresolvedMedicationOnly,
        [FromQuery] bool awaitingVerificationOnly,
        [FromQuery] string? search,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new GetPharmacyQueueQuery(
            status, priority, pharmacyLocationId, patientId,
            unresolvedMedicationOnly, awaitingVerificationOnly, search, limit == 0 ? 100 : limit);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPharmacyOrderQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Every version of this clinical order, oldest first, with what changed between each pair and
    /// what was dispensed under it (spec §15; HIS-082).
    /// </summary>
    [HttpGet("{id:guid}/versions")]
    public async Task<IActionResult> Versions(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPharmacyOrderVersionsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Maps an order whose clinical catalog entry has no linked pharmacy concept.</summary>
    [HttpPut("{id:guid}/medication")]
    public async Task<IActionResult> ResolveMedication(
        Guid id, [FromBody] ResolveMedicationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveOrderMedicationCommand(id, request.MedicationConceptId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/location")]
    public async Task<IActionResult> AssignLocation(
        Guid id, [FromBody] AssignLocationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignOrderToLocationCommand(id, request.PharmacyLocationId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The dispensing pipeline as five columns with true counts, cards and SLA state (HIS-062).</summary>
    [HttpGet("board")]
    public async Task<IActionResult> Board(
        [FromQuery] Guid? pharmacyLocationId, [FromQuery] string? search, [FromQuery] int cardsPerStage, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetQueueBoardQuery(pharmacyLocationId, search, cardsPerStage == 0 ? 50 : cardsPerStage), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>A card (or a selection) dropped in another column: the domain transition, or a per-order refusal.</summary>
    [HttpPost("board/move")]
    public async Task<IActionResult> Move([FromBody] MoveQueueOrdersRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MoveQueueOrdersCommand(request.PharmacyOrderIds, request.TargetStage), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Verify a selection: only orders with nothing in their safety context to read; the rest are refused to the review screen.</summary>
    [HttpPost("board/verify")]
    public async Task<IActionResult> BulkVerify([FromBody] BulkVerifyQueueOrdersRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new BulkVerifyQueueOrdersCommand(request.PharmacyOrderIds), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/priority")]
    public async Task<IActionResult> SetPriority(
        Guid id, [FromBody] SetPriorityRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetOrderPriorityCommand(id, request.Priority), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record ResolveMedicationRequest(Guid MedicationConceptId);

public sealed record AssignLocationRequest(Guid PharmacyLocationId);

public sealed record MoveQueueOrdersRequest(IReadOnlyList<Guid> PharmacyOrderIds, QueueStage TargetStage);

public sealed record BulkVerifyQueueOrdersRequest(IReadOnlyList<Guid> PharmacyOrderIds);

public sealed record SetPriorityRequest(OrderPriority Priority);

/// <summary>
/// Pharmacist clinical verification and the prescriber conversation around it (spec §16). Verification
/// is a pharmacy domain decision, not a generic approval, so it does not route through the workflow
/// platform.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/verification")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyVerificationController(ISender sender) : ControllerBase
{
    /// <summary>Everything the pharmacist needs on screen before deciding: allergies, other medications, formulary status.</summary>
    [HttpGet("orders/{pharmacyOrderId:guid}/context")]
    public async Task<IActionResult> Context(Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetVerificationContextQuery(pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("orders/{pharmacyOrderId:guid}")]
    public async Task<IActionResult> History(Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOrderVerificationsQuery(pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Verify(VerifyPharmacyOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("clarifications")]
    public async Task<IActionResult> OpenClarifications([FromQuery] Guid? pharmacyOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOpenClarificationsQuery(pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("clarifications")]
    public async Task<IActionResult> RaiseClarification(RaiseClarificationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("clarifications/{id:guid}/answer")]
    public async Task<IActionResult> AnswerClarification(
        Guid id, [FromBody] AnswerClarificationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AnswerClarificationCommand(id, request.Response), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record AnswerClarificationRequest(string Response);

/// <summary>
/// Dispensing (spec §24). Finalizing a dispense issues stock through Inventory and records the
/// returned transaction id on every line, so pharmacy and the stock ledger always reconcile.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/dispenses")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyDispensesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? pharmacyOrderId,
        [FromQuery] Guid? patientId,
        [FromQuery] DispenseStatus? status,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListDispensesQuery(pharmacyOrderId, patientId, status, limit == 0 ? 100 : limit);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDispenseQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sends the unissued lines of a StockIssuePending dispense to Inventory again under the same keys (spec §24; HIS-075). A no-op on a dispense that is not pending.</summary>
    [HttpPost("{id:guid}/retry-stock-issue")]
    public async Task<IActionResult> RetryStockIssue(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RetryStockIssueCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Dispensed-versus-issued reconciliation (spec §8.1; HIS-075): lines whose Inventory issue is missing, absent, or of a different quantity.</summary>
    [HttpGet("issue-reconciliation")]
    public async Task<IActionResult> IssueReconciliation(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? pharmacyLocationId, [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DispenseIssueReconciliationQuery(from, to, pharmacyLocationId, limit == 0 ? 500 : limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Eligible lots for a product at a location, FEFO-first. Live from Inventory, never cached.</summary>
    [HttpGet("lots")]
    public async Task<IActionResult> DispensableLots(
        [FromQuery] Guid medicationProductId, [FromQuery] Guid pharmacyLocationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDispensableLotsQuery(medicationProductId, pharmacyLocationId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The candidate lots with the policy applied (spec §10; HIS-073): ordered by the medication's
    /// rule, one suggested, those with too little shelf life for the order marked blocked, and what
    /// the pharmacist may override. The same evaluation the dispense enforces.
    /// </summary>
    [HttpGet("lots/suggest")]
    public async Task<IActionResult> SuggestLots(
        [FromQuery] Guid medicationProductId, [FromQuery] Guid pharmacyLocationId, [FromQuery] Guid? pharmacyOrderId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SuggestLotsQuery(medicationProductId, pharmacyLocationId, pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The lot selection policy in force for a facility (or the enterprise default).</summary>
    [HttpGet("lot-selection-policy")]
    public async Task<IActionResult> LotSelectionPolicy([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetLotSelectionPolicyQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("lot-selection-policy")]
    public async Task<IActionResult> SaveLotSelectionPolicy(SaveLotSelectionPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>When a verified order holds its stock (spec §8.1; HIS-074), for a facility or the enterprise default.</summary>
    [HttpGet("reservation-policy")]
    public async Task<IActionResult> ReservationPolicy([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPharmacyReservationPolicyQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("reservation-policy")]
    public async Task<IActionResult> SaveReservationPolicy(SavePharmacyReservationPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Finalize(FinalizeDispenseCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Render-ready labels, one per dispense line (spec §26): patient, medication, instruction,
    /// quantity, lot, expiry, beyond-use date, the safety markers and the GS1 DataMatrix payload,
    /// in the chosen dispense template's size. The browser prints them; no print server.
    /// </summary>
    /// <param name="lines">Only these lines; every line when empty.</param>
    /// <param name="templateId">A specific dispense template; the default one when empty.</param>
    [HttpGet("{id:guid}/labels")]
    public async Task<IActionResult> Labels(
        Guid id, [FromQuery] Guid[]? lines, [FromQuery] Guid? templateId, CancellationToken cancellationToken)
    {
        var query = new GetDispenseLabelsQuery(id, lines is { Length: > 0 } ? lines : null, templateId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Reverses a finalized dispense as a correction (spec §28, HIS-056): inside the reversal
    /// window, nothing administered, not a compounded preparation. Stock goes back through a paired
    /// Inventory reversal on the same lot, Billing is credited per line, and controlled medication
    /// needs a witness. The dispense is undone whole; a partial correction is a return.
    /// </summary>
    [HttpPost("{id:guid}/reverse")]
    public async Task<IActionResult> Reverse(Guid id, ReverseDispenseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReverseDispenseCommand(id, request.Reason, request.WitnessUserId), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record ReverseDispenseRequest(string Reason, Guid? WitnessUserId = null);

/// <summary>
/// Unit-dose cycle fill (spec §25, §12): what a ward needs in the next N hours from the eMAR schedule,
/// and the one action that fills it as a batch of partial fills under a ward delivery manifest.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/cycle-fill")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CycleFillController(ISender sender) : ControllerBase
{
    /// <summary>The doses due on the ward in the window, less what the ward holds, with the lines the cycle will not fill and why.</summary>
    [HttpGet("proposal")]
    public async Task<IActionResult> Proposal(
        [FromQuery] Guid wardId, [FromQuery] Guid pharmacyLocationId, [FromQuery] int windowHours = 24, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetCycleFillProposalQuery(wardId, pharmacyLocationId, windowHours), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Fills the accepted lines as partial fills in one transaction and returns the delivery manifest; the same proposal executed again returns the fills it already made.</summary>
    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Execute(ExecuteCycleFillCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}

/// <summary>
/// What a pharmacy handheld scan resolves to (spec §26; HIS-067): a dispense label to its line, a
/// cycle-fill manifest key to the fills it made and their delivery state, a register location code
/// to the controlled products the register holds there. The code's shape decides which.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/scan")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyScanController(ISender sender) : ControllerBase
{
    public sealed record ScanRequest(string Code);

    /// <summary>Resolves a manifest key, a register location code, or a GS1 payload / element string / bare label serial (with any lot or expiry mismatch as a warning); <c>kind</c> says which came back.</summary>
    [HttpPost]
    public async Task<IActionResult> Resolve(ScanRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolvePharmacyScanQuery(request.Code), cancellationToken);
        return result.ToActionResult(this);
    }
}
