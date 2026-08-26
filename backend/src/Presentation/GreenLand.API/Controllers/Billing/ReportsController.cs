using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.Reports.Queries.GetTrialBalance;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Financial Statements (spec §6) -- read-only reports built from the General Ledger. Starts with
/// the most basic one, Trial Balance; Balance Sheet, Income Statement, Cash Flow Statement, etc.
/// are not built yet.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/reports")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ReportsController(ISender sender) : ControllerBase
{
    /// <summary>Cumulative debit/credit totals per account from the start of the fiscal year through
    /// the given period, for every account with any Posted/Reversed activity.</summary>
    [HttpGet("trial-balance")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> TrialBalance([FromQuery] Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTrialBalanceQuery(fiscalPeriodId), cancellationToken);
        return result.ToActionResult(this);
    }
}
