using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetIncomeStatement;

/// <summary>Spec §6 Financial Statements. Revenue/Expenses, cumulative from fiscal-year start
/// through the given period -- unlike Balance Sheet accounts, this *is* the correct scope for
/// Revenue/Expense: they're temporary/nominal accounts that reset each fiscal year in real
/// accounting (via closing entries this system doesn't build yet, spec §116-119), so "since this
/// fiscal year started" is exactly what an Income Statement should show, not a gap.</summary>
public sealed record GetIncomeStatementQuery(Guid FiscalPeriodId) : IQuery<Result<IncomeStatementDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
