using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.DTOs;

namespace GreenLand.Application.Features.Billing.JournalEntries.Queries.ListJournalEntries;

/// <summary>BranchId/CompanyId are forced to the caller's own assigned data scope where a restriction
/// applies (spec §60), regardless of what is asked for here. Filters to an entry with at least one line
/// carrying the branch/company -- journal entries carry these dimensions per line, not on the header.</summary>
public sealed record ListJournalEntriesQuery(Guid? FiscalPeriodId = null)
    : IQuery<Result<IReadOnlyList<JournalEntrySummaryDto>>>, IRequirePermission, IBranchScopedQuery, ICompanyScopedQuery
{
    public string PermissionCode => "billing:journal-entries:read";

    public Guid? BranchId { get; set; }

    public Guid? CompanyId { get; set; }
}
