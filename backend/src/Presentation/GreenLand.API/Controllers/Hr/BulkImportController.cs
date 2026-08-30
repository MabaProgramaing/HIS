using GreenLand.API.Common;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.BulkImport;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>
/// P2 gap-analysis finding (spec §130-ish migration tooling): "no bulk-import tooling for employees, opening
/// leave balances, or historical contracts -- everything is one-record-at-a-time today." Each endpoint here
/// parses an uploaded CSV and dispatches one real command per row (see <see cref="BulkImportRunner"/>) --
/// there is no separate, laxer validation path for a bulk-imported record versus a hand-entered one. Runs
/// synchronously within the request rather than as a background job: <see cref="MaxRows"/> keeps a single
/// upload well within an ordinary request timeout, an appropriate boundary for what is realistically a rare,
/// one-time administrative operation (initial system setup / migrating a facility's existing records), not a
/// high-volume recurring pipeline.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/bulk-import")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class BulkImportController(ISender sender, IApplicationDbContext dbContext) : ControllerBase
{
    private const long MaxUploadSizeBytes = 5 * 1024 * 1024;
    private const int MaxRows = 1000;

    [HttpPost("employees")]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadSizeBytes)]
    public async Task<IActionResult> ImportEmployees(IFormFile file, CancellationToken cancellationToken)
    {
        var rowsResult = await ReadRowsAsync(file);

        if (rowsResult.Error is not null)
            return BadRequest(new { error = rowsResult.Error });

        var result = await BulkImportRunner.RunAsync(
            sender, rowsResult.Rows!, (row, ct) => EmployeeBulkImportRowMapper.MapRowAsync(dbContext, row, ct), cancellationToken);

        return Ok(result);
    }

    [HttpPost("leave-balances")]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadSizeBytes)]
    public async Task<IActionResult> ImportLeaveBalances(IFormFile file, CancellationToken cancellationToken)
    {
        var rowsResult = await ReadRowsAsync(file);

        if (rowsResult.Error is not null)
            return BadRequest(new { error = rowsResult.Error });

        var result = await BulkImportRunner.RunAsync(
            sender, rowsResult.Rows!, (row, ct) => LeaveBalanceBulkImportRowMapper.MapRowAsync(dbContext, row, ct), cancellationToken);

        return Ok(result);
    }

    [HttpPost("contracts")]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadSizeBytes)]
    public async Task<IActionResult> ImportContracts(IFormFile file, CancellationToken cancellationToken)
    {
        var rowsResult = await ReadRowsAsync(file);

        if (rowsResult.Error is not null)
            return BadRequest(new { error = rowsResult.Error });

        var result = await BulkImportRunner.RunAsync(
            sender, rowsResult.Rows!, (row, ct) => ContractBulkImportRowMapper.MapRowAsync(dbContext, row, ct), cancellationToken);

        return Ok(result);
    }

    private static async Task<(IReadOnlyList<IReadOnlyDictionary<string, string>>? Rows, string? Error)> ReadRowsAsync(IFormFile file)
    {
        if (file is null || file.Length == 0)
            return (null, "A non-empty CSV file is required.");

        await using var stream = file.OpenReadStream();
        var rows = CsvImportHelper.ParseRows(stream);

        if (rows.Count == 0)
            return (null, "The CSV file has no data rows.");

        if (rows.Count > MaxRows)
            return (null, $"This file has {rows.Count} data rows -- a single import is limited to {MaxRows}. Split it into smaller files.");

        return (rows, null);
    }
}
