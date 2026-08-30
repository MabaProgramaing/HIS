using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.MarkPayrollJournalEntryExported;

public sealed record MarkPayrollJournalEntryExportedCommand(Guid PayrollJournalEntryId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:payroll-accounting:write";

    public string EntityName => "PayrollJournalEntry";

    public string? EntityId => PayrollJournalEntryId.ToString();
}
