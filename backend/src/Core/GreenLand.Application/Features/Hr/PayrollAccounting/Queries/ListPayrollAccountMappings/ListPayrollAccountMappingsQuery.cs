using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollAccounting.DTOs;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollAccountMappings;

public sealed record ListPayrollAccountMappingsQuery(bool IncludeInactive = false) : IQuery<Result<List<PayrollAccountMappingDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-accounting:read";
}
