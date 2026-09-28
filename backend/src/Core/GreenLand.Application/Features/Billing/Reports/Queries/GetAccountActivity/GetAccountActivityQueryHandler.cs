using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetAccountActivity;

public sealed class GetAccountActivityQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAccountActivityQuery, Result<AccountActivityDto>>
{
    public async Task<Result<AccountActivityDto>> Handle(GetAccountActivityQuery request, CancellationToken cancellationToken)
    {
        var account = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId, cancellationToken);

        if (account is null)
            return Result.Failure<AccountActivityDto>(Error.NotFound("AccountActivity.AccountNotFound", $"Account '{request.AccountId}' was not found."));

        var query =
            from l in dbContext.JournalEntryLines.AsNoTracking()
            join e in dbContext.JournalEntries.AsNoTracking() on l.JournalEntryId equals e.Id
            where l.AccountId == request.AccountId
                && (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed)
                && e.EntryDate >= request.From && e.EntryDate <= request.To
            select new { l, e };

        if (request.CompanyId is { } companyId)
            query = query.Where(x => x.l.CompanyId == companyId);

        if (request.BranchId is { } branchId)
            query = query.Where(x => x.l.BranchId == branchId);

        var rows = await query
            .OrderBy(x => x.e.EntryDate).ThenBy(x => x.e.Number)
            .Select(x => new AccountActivityLineDto(
                x.e.Id, x.e.Number, x.e.EntryDate, x.l.Description ?? x.e.Description, x.e.Status.ToString(),
                x.l.BaseCurrencyDebitAmount, x.l.BaseCurrencyCreditAmount, x.e.SourceType, x.e.SourceId))
            .ToListAsync(cancellationToken);

        var dto = new AccountActivityDto(
            account.Id, account.Code, account.Name, request.From, request.To,
            rows, rows.Sum(l => l.Debit), rows.Sum(l => l.Credit));

        return Result.Success(dto);
    }
}
