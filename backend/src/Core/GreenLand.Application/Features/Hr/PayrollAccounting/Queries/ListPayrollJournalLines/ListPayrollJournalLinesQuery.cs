using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollAccounting.DTOs;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollJournalLines;

public sealed record ListPayrollJournalLinesQuery(Guid PayrollJournalEntryId) : IQuery<Result<List<PayrollJournalLineDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-accounting:read";
}
