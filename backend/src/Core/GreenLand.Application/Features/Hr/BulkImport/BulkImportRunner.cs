using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BulkImport.DTOs;
using MediatR;

namespace GreenLand.Application.Features.Hr.BulkImport;

/// <summary>P2 gap-analysis finding (spec §130-ish "migration tooling"): shared plumbing for every bulk
/// importer under this feature, so each one only supplies its own CSV-row-to-command mapping -- the actual
/// per-row dispatch always goes through the exact same real MediatR command a single-record admin screen
/// already uses (<c>HireEmployeeCommand</c>, <c>CreateContractCommand</c>, etc.), so a bulk import can never
/// take a laxer validation path than a one-at-a-time entry would. A row that fails to map (e.g. an unknown
/// employee number) never reaches <see cref="ISender.Send"/> at all -- it's recorded as a failed row directly,
/// the same outcome shape as a row whose real command rejected it.</summary>
public static class BulkImportRunner
{
    public static async Task<BulkImportResultDto> RunAsync<TCommand>(
        ISender sender,
        IReadOnlyList<IReadOnlyDictionary<string, string>> rows,
        Func<IReadOnlyDictionary<string, string>, CancellationToken, Task<Result<TCommand>>> mapRow,
        CancellationToken cancellationToken)
        where TCommand : IRequest<Result<Guid>>
    {
        var rowResults = new List<BulkImportRowResultDto>();

        for (var i = 0; i < rows.Count; i++)
        {
            var rowNumber = i + 1;
            var mapped = await mapRow(rows[i], cancellationToken);

            if (mapped.IsFailure)
            {
                rowResults.Add(new BulkImportRowResultDto(rowNumber, false, null, $"{mapped.FirstError.Code}: {mapped.FirstError.Message}"));
                continue;
            }

            var result = await sender.Send(mapped.Value, cancellationToken);

            rowResults.Add(result.IsSuccess
                ? new BulkImportRowResultDto(rowNumber, true, result.Value.ToString(), null)
                : new BulkImportRowResultDto(rowNumber, false, null, $"{result.FirstError.Code}: {result.FirstError.Message}"));
        }

        return new BulkImportResultDto(rows.Count, rowResults.Count(r => r.Success), rowResults.Count(r => !r.Success), rowResults);
    }
}
