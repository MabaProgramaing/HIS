using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsurancePlan;
using GreenLand.Application.Features.Hr.Insurance.Commands.SetInsurancePlanActive;
using GreenLand.Application.Features.Hr.Insurance.Commands.UpdateInsurancePlan;
using GreenLand.Application.Features.Hr.Insurance.Queries.ListInsurancePlans;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/insurance-plans")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class InsurancePlansController(ISender sender) : ControllerBase
{
    public sealed record ActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? insuranceProviderId, [FromQuery] InsuranceCoverageType? coverageType, [FromQuery] bool? isActive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListInsurancePlansQuery(insuranceProviderId, coverageType, isActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateInsurancePlanCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateInsurancePlanCommand(id, request.Name, request.DefaultEmployeeContribution, request.DefaultEmployerContribution, request.CoverageDetails), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record UpdateRequest(string Name, decimal DefaultEmployeeContribution, decimal DefaultEmployerContribution, string? CoverageDetails);

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] ActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetInsurancePlanActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
