using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.DTOs;

namespace GreenLand.Application.Features.Billing.JournalEntries.Queries.GetJournalEntryById;

public sealed record GetJournalEntryByIdQuery(Guid Id) : IQuery<Result<JournalEntryDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
