using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsuranceProvider;
using GreenLand.Application.Features.Hr.Insurance.Commands.SetInsuranceProviderActive;
using GreenLand.Application.Features.Hr.Insurance.Commands.UpdateInsuranceProvider;
using GreenLand.Application.Features.Hr.Insurance.Queries.ListInsuranceProviders;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/insurance-providers")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class InsuranceProvidersController(ISender sender) : ControllerBase
{
    public sealed record ActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool? isActive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListInsuranceProvidersQuery(isActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateInsuranceProviderCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateInsuranceProviderCommand(id, request.Name, request.ContactInfo), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record UpdateRequest(string Name, string? ContactInfo);

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] ActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetInsuranceProviderActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
