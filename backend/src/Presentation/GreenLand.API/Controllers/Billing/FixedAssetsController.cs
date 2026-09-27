using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Companies;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.DisposeFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RecordAssetImpairment;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RevalueFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.MergeFixedAssets;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.SellFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.SplitFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.TransferFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListAssetImpairments;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListDepreciationEntries;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListRevaluationEntries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages fixed assets and their depreciation -- straight-line, declining balance, double declining and units of production (spec §36-38). Creation posts no
/// Journal Entry -- acquisition is assumed already recorded elsewhere; <see cref="RunDepreciation"/>
/// and <see cref="Dispose"/> are the events that post real GL movement.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/fixed-assets")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class FixedAssetsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListFixedAssetsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Registers a new asset for depreciation tracking.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateFixedAssetCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Lists the asset's depreciation ledger, newest period first.</summary>
    [HttpGet("{id:guid}/depreciation-entries")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListDepreciationEntries(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListDepreciationEntriesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Posts one period's straight-line depreciation. Posts Dr Depreciation Expense, Cr
    /// Accumulated Depreciation.</summary>
    [HttpPost("{id:guid}/run-depreciation")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RunDepreciation(Guid id, [FromBody] RunDepreciationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RunDepreciationCommand(id, request.FiscalPeriodId, request.PeriodEndDate, request.UnitsProduced), cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Moves it to a group company, or out of any with null; later postings carry that company.</summary>
    [HttpPut("{id:guid}/company")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AssignCompany(Guid id, [FromBody] AssignCompanyRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new AssignFixedAssetCompanyCommand(id, request.CompanyId), cancellationToken)).ToActionResult(this);

    public sealed record AssignCompanyRequest(Guid? CompanyId);

    public sealed record RunDepreciationRequest(Guid FiscalPeriodId, DateOnly PeriodEndDate, decimal? UnitsProduced = null);

    /// <summary>Writes the asset off the books. Posts Dr Accumulated Depreciation (if any), Dr the
    /// caller-chosen Loss on Disposal account for the remaining net book value (if any), Cr the
    /// asset's own cost account for the full original cost.</summary>
    [HttpPost("{id:guid}/dispose")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Dispose(Guid id, [FromBody] DisposeFixedAssetRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DisposeFixedAssetCommand(id, request.FiscalPeriodId, request.DisposalDate, request.LossOnDisposalAccountId, request.Description),
            cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record DisposeFixedAssetRequest(Guid FiscalPeriodId, DateOnly DisposalDate, Guid LossOnDisposalAccountId, string? Description);

    /// <summary>Sells the asset for real proceeds. Posts Dr the proceeds account, Dr Accumulated
    /// Depreciation (if any), Cr the asset's own cost account for the full original cost, and a
    /// gain/loss plug line for the difference between proceeds and net book value.</summary>
    [HttpPost("{id:guid}/sell")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Sell(Guid id, [FromBody] SellFixedAssetRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SellFixedAssetCommand(id, request.FiscalPeriodId, request.DisposalDate, request.SaleProceeds, request.ProceedsAccountId, request.GainOrLossAccountId, request.Description),
            cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record SellFixedAssetRequest(Guid FiscalPeriodId, DateOnly DisposalDate, decimal SaleProceeds, Guid ProceedsAccountId, Guid GainOrLossAccountId, string? Description);

    /// <summary>Lists the asset's impairment ledger, newest first.</summary>
    [HttpGet("{id:guid}/impairments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListImpairments(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAssetImpairmentsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records a one-off impairment write-down. Posts Dr the caller-chosen Impairment Loss
    /// account, Cr Accumulated Depreciation (the same contra-asset account depreciation uses). The
    /// asset stays Active. The amount cannot exceed the asset's current net book value.</summary>
    [HttpPost("{id:guid}/impairments")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecordImpairment(Guid id, [FromBody] RecordAssetImpairmentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordAssetImpairmentCommand(id, request.FiscalPeriodId, request.ImpairmentDate, request.ImpairmentAmount, request.ImpairmentLossAccountId, request.Description),
            cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record RecordAssetImpairmentRequest(Guid FiscalPeriodId, DateOnly ImpairmentDate, decimal ImpairmentAmount, Guid ImpairmentLossAccountId, string? Description);

    /// <summary>Assigns (or, with a null body value, clears) which cost center this asset currently
    /// belongs to.</summary>
    [HttpPut("{id:guid}/cost-center")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Transfer(Guid id, [FromBody] TransferFixedAssetRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TransferFixedAssetCommand(id, request.CostCenterId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record TransferFixedAssetRequest(Guid? CostCenterId);

    /// <summary>Lists the asset's revaluation ledger, newest first.</summary>
    [HttpGet("{id:guid}/revaluations")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListRevaluations(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRevaluationEntriesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Adjusts the asset's carrying value up or down. A positive amount posts Dr the
    /// asset's own cost account / Cr the caller-chosen Revaluation Adjustment account; a negative
    /// amount posts the reverse. The asset stays Active.</summary>
    [HttpPost("{id:guid}/revaluations")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Revalue(Guid id, [FromBody] RevalueFixedAssetRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RevalueFixedAssetCommand(id, request.FiscalPeriodId, request.RevaluationDate, request.AdjustmentAmount, request.RevaluationAccountId, request.Description),
            cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record RevalueFixedAssetRequest(Guid FiscalPeriodId, DateOnly RevaluationDate, decimal AdjustmentAmount, Guid RevaluationAccountId, string? Description);

    /// <summary>Divides an Active asset with no depreciation/impairment/revaluation history yet into
    /// two or more independently-tracked assets. Posts nothing to the GL -- the total booked cost is
    /// unchanged, only how it is subdivided across asset records. The original asset becomes
    /// Disposed once split.</summary>
    [HttpPost("{id:guid}/split")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Split(Guid id, [FromBody] SplitFixedAssetRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SplitFixedAssetCommand(id, request.Parts), cancellationToken);
        return result.IsSuccess ? Ok(new { childAssetIds = result.Value }) : result.ToActionResult(this);
    }

    public sealed record SplitFixedAssetRequest(IReadOnlyList<SplitFixedAssetPart> Parts);

    /// <summary>Combines two or more Active assets, none with any depreciation/impairment/
    /// revaluation history yet, into one new asset. The sources must share the same three GL
    /// accounts; the merged asset inherits them and its own acquisition cost is the sources' costs
    /// summed. Posts nothing to the GL. Each source becomes Disposed.</summary>
    [HttpPost("merge")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Merge([FromBody] MergeFixedAssetsRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new MergeFixedAssetsCommand(
                request.SourceFixedAssetIds, request.Code, request.Name, request.SerialNumber,
                request.AcquisitionDate, request.ResidualValue, request.UsefulLifeMonths, request.DepreciationStartDate),
            cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record MergeFixedAssetsRequest(
        IReadOnlyList<Guid> SourceFixedAssetIds,
        string Code,
        string Name,
        string? SerialNumber,
        DateOnly AcquisitionDate,
        decimal ResidualValue,
        int UsefulLifeMonths,
        DateOnly DepreciationStartDate);
}
