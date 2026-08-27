using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.DTOs;

namespace GreenLand.Application.Features.Billing.JournalEntries.Queries.ListJournalEntries;

public sealed record ListJournalEntriesQuery(Guid? FiscalPeriodId = null)
    : IQuery<Result<IReadOnlyList<JournalEntrySummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
