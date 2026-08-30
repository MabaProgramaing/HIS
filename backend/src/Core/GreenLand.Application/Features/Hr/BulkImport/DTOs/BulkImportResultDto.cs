namespace GreenLand.Application.Features.Hr.BulkImport.DTOs;

/// <summary>One CSV data row's outcome -- <see cref="RowNumber"/> is 1-based counting only data rows (the
/// header is not row 1), matching what a caller looking at "row 5 failed" would expect to find by counting
/// lines in their spreadsheet minus the header.</summary>
public sealed record BulkImportRowResultDto(int RowNumber, bool Success, string? CreatedId, string? Error);

public sealed record BulkImportResultDto(
    int TotalRows, int SuccessCount, int FailureCount, IReadOnlyList<BulkImportRowResultDto> Rows);
