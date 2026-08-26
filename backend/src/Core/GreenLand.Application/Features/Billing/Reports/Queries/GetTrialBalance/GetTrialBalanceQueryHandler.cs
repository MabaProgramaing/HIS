using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetTrialBalance;

public sealed class GetTrialBalanceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTrialBalanceQuery, Result<TrialBalanceDto>>
{
    public async Task<Result<TrialBalanceDto>> Handle(GetTrialBalanceQuery request, CancellationToken cancellationToken)
    {
        var activity = await PeriodToDateActivity.ComputeAsync(dbContext, request.FiscalPeriodId, cancellationToken);

        if (activity is null)
            return Result.Failure<TrialBalanceDto>(Error.NotFound("TrialBalance.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var accountIds = activity.Totals.Select(t => t.AccountId).ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var accountLines = activity.Totals
            .Select(t =>
            {
                var account = accountsById[t.AccountId];
                return new TrialBalanceLineDto(
                    account.Id, account.Code, account.Name, account.Type.ToString(), account.NormalBalance.ToString(),
                    t.TotalDebit, t.TotalCredit, t.TotalDebit - t.TotalCredit);
            })
            .OrderBy(l => l.AccountCode)
            .ToList();

        var dto = new TrialBalanceDto(
            activity.FiscalYear.Id, activity.FiscalYear.Name, activity.Period.Id, activity.Period.Name,
            accountLines, accountLines.Sum(l => l.TotalDebit), accountLines.Sum(l => l.TotalCredit));

        return Result.Success(dto);
    }
}
