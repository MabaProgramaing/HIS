using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

/// <summary>
/// A named set of filters a person keeps for one report (HIS-069): the report's key and the query
/// string the report page reads, so "run" is a navigation and nothing here knows a report's fields.
/// Per user -- a saved filter is a habit, not a shared definition.
/// </summary>
public sealed class SavedReportFilter : AuditableEntity
{
    public Guid UserId { get; private set; }

    /// <summary>The catalogue key (<c>inventory.stock-overview</c>).</summary>
    public string ReportKey { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    /// <summary>The filters as the page's query string, without the leading <c>?</c> (<c>warehouseId=…&amp;days=30</c>).</summary>
    public string QueryString { get; private set; } = null!;

    private SavedReportFilter()
    {
    }

    public static SavedReportFilter Create(Guid userId, string reportKey, string name, string queryString)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User is required.", nameof(userId));

        if (string.IsNullOrWhiteSpace(reportKey))
            throw new ArgumentException("Report key is required.", nameof(reportKey));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A name is required.", nameof(name));

        return new SavedReportFilter
        {
            UserId = userId,
            ReportKey = reportKey.Trim(),
            Name = name.Trim(),
            QueryString = (queryString ?? string.Empty).TrimStart('?'),
        };
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A name is required.", nameof(name));

        Name = name.Trim();
    }

    public void Replace(string queryString) => QueryString = (queryString ?? string.Empty).TrimStart('?');
}
