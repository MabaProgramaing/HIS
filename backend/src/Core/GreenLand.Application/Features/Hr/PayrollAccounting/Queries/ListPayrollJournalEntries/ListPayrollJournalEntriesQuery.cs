using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollAccounting.DTOs;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollJournalEntries;

public sealed record ListPayrollJournalEntriesQuery(Guid? PayrollRunId) : IQuery<Result<List<PayrollJournalEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-accounting:read";
}
