namespace GreenLand.Application.Features.Hr.Reports.DTOs;

/// <summary>One column of a <see cref="ReportResultDto"/> -- <see cref="Key"/> is the matching key in each
/// row's dictionary, <see cref="Label"/> is the human-readable header (used for CSV export).</summary>
public sealed record ReportColumn(string Key, string Label);

/// <summary>
/// A generic tabular result shared by every concrete report query under Features/Hr/Reports (spec §106-115).
/// Each report query still computes its own real data with its own filters -- this is only the shared
/// output shape, so every report can be paginated, rendered, and CSV-exported the same way rather than each
/// needing a bespoke DTO. This is deliberately not a configurable report-builder: the set of reports, their
/// filters, and what each column means are fixed in code per report type, not assembled at runtime.
/// </summary>
public sealed record ReportResultDto(
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    int TotalCount,
    int PageNumber,
    int PageSize)
{
    /// <summary>P2 gap-analysis finding (spec §106): "reports have no field/row-level permission
    /// restriction." Every report query shares the single flat <c>hr:reports:read</c> permission by design
    /// (so a report-viewer role never needs every domain permission the underlying data would otherwise
    /// require -- see <c>GetCredentialingReportQuery</c>'s own doc comment) -- this second, narrower tier
    /// gates the specific per-employee financial/peer-review-outcome columns that are individually
    /// identifying, the same way <c>EmployeeDto.PiiPermissionCode</c> gates bank/national-ID fields.</summary>
    public const string SensitiveDataPermissionCode = "hr:reports:sensitive:read";

    public const string RedactedPlaceholder = "[Redacted -- requires hr:reports:sensitive:read]";
}
