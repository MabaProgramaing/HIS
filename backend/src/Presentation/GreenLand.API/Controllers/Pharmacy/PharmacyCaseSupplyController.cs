using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.CaseSupply;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Medicines supplied to a surgical case (spec §14; HIS-126): what was issued, what became of it,
/// the count back with a witness where a controlled medicine was carried, and the close that writes
/// the controlled lines to the register.
///
/// <para>
/// The anaesthetic chart stays the clinical narrative and is never written here. The one place the
/// two meet is a presence check: a medicine given on the chart that was never issued to the case.
/// </para>
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/case-supply")]
public sealed class PharmacyCaseSupplyController(ISender sender) : ControllerBase
{
    /// <summary>The supply record for a case, its lines, and anything given but never issued.</summary>
    [HttpGet("{surgeryCaseId:guid}")]
    public async Task<IActionResult> ForCase(Guid surgeryCaseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CaseSupplyQuery(surgeryCaseId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Open(OpenCaseSupplyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/lines")]
    public async Task<IActionResult> Issue(Guid id, IssueRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new IssueToCaseCommand(id, request.MedicationProductId, request.Quantity, request.StockLotId),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Records what became of one line: used, wasted, returned, and why any remainder is left over.</summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/account")]
    public async Task<IActionResult> Account(
        Guid id, Guid lineId, AccountRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AccountForCaseLineCommand(
                id, lineId, request.Used, request.Wasted, request.Returned,
                request.VarianceReason, request.VarianceReasonItemId),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The count back. A controlled line makes the two signatures mandatory.</summary>
    [HttpPost("{id:guid}/reconcile")]
    public async Task<IActionResult> Reconcile(Guid id, ReconcileRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ReconcileCaseSupplyCommand(id, request.CountedByUserId, request.WitnessUserId), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Closes the record. Refused while any variance is unexplained.</summary>
    [HttpPost("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseCaseSupplyCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record IssueRequest(Guid MedicationProductId, decimal Quantity, Guid? StockLotId);

    public sealed record AccountRequest(
        decimal Used,
        decimal Wasted,
        decimal Returned,
        string? VarianceReason,
        Guid? VarianceReasonItemId);

    public sealed record ReconcileRequest(Guid? CountedByUserId, Guid? WitnessUserId);
}
