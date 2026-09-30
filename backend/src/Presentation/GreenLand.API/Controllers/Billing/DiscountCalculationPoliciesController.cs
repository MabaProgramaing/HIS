using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.Discounts.Commands.SetDiscountCalculationPolicy;
using GreenLand.Application.Features.Billing.Discounts.Queries.ListDiscountCalculationPolicies;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// The discount calculation order (spec §43) -- which of the Line, Item and Invoice stages applies first,
/// and whether tax is charged before or after discount -- one per direction (sales, purchases).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/discount-calculation-policies")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class DiscountCalculationPoliciesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListDiscountCalculationPoliciesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets the calculation order for one direction. Applies to invoices drafted from now on;
    /// drafts priced under the previous order are refused at posting and must be recreated.</summary>
    [HttpPut("{direction}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Set(DiscountDirection direction, [FromBody] SetPolicyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SetDiscountCalculationPolicyCommand(direction, request.FirstStage, request.SecondStage, request.ThirdStage, request.TaxBase),
            cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetPolicyRequest(DiscountStage FirstStage, DiscountStage SecondStage, DiscountStage ThirdStage, DiscountTaxBase TaxBase);
}
