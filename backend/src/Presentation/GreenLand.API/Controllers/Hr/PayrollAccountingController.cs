using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.PayrollAccounting.Commands.CreatePayrollAccountMapping;
using GreenLand.Application.Features.Hr.PayrollAccounting.Commands.GeneratePayrollJournalEntry;
using GreenLand.Application.Features.Hr.PayrollAccounting.Commands.MarkPayrollJournalEntryExported;
using GreenLand.Application.Features.Hr.PayrollAccounting.Commands.SetPayrollAccountMappingActive;
using GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollAccountMappings;
using GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollJournalEntries;
using GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollJournalLines;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/payroll-accounting")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PayrollAccountingController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    public sealed record GenerateJournalEntryRequest(Guid PayrollRunId);

    [HttpGet("mappings")]
    public async Task<IActionResult> ListMappings([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayrollAccountMappingsQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("mappings")]
    [Idempotent]
    public async Task<IActionResult> CreateMapping(CreatePayrollAccountMappingCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("mappings/{id:guid}/active")]
    public async Task<IActionResult> SetMappingActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPayrollAccountMappingActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("journal-entries")]
    public async Task<IActionResult> ListJournalEntries([FromQuery] Guid? payrollRunId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayrollJournalEntriesQuery(payrollRunId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("journal-entries/{id:guid}/lines")]
    public async Task<IActionResult> ListJournalLines(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPayrollJournalLinesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("journal-entries")]
    [Idempotent]
    public async Task<IActionResult> GenerateJournalEntry(GenerateJournalEntryRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GeneratePayrollJournalEntryCommand(request.PayrollRunId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("journal-entries/{id:guid}/mark-exported")]
    public async Task<IActionResult> MarkJournalEntryExported(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkPayrollJournalEntryExportedCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
