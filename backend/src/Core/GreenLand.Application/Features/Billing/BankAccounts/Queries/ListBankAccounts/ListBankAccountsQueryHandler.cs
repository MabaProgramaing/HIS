using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankAccounts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankAccounts.Queries.ListBankAccounts;

public sealed class ListBankAccountsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBankAccountsQuery, Result<IReadOnlyList<BankAccountDto>>>
{
    public async Task<Result<IReadOnlyList<BankAccountDto>>> Handle(ListBankAccountsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.BankAccounts.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(a => a.IsActive);

        if (request.CompanyId is { } companyId)
            query = query.Where(a => a.CompanyId == companyId);

        var bankAccounts = await query.OrderBy(a => a.Code).ToListAsync(cancellationToken);

        var glAccountIds = bankAccounts.Select(a => a.GlAccountId).Distinct().ToList();
        var glAccountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => glAccountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => (a.Code, a.Name), cancellationToken);

        var dtos = bankAccounts.Select(a => new BankAccountDto(
            a.Id, a.Code, a.Name, a.BankName, a.AccountNumber, a.Iban, a.Swift,
            a.GlAccountId, glAccountsById[a.GlAccountId].Code, glAccountsById[a.GlAccountId].Name, a.IsActive, a.CompanyId, a.CurrencyCode))
            .ToList();

        return Result.Success<IReadOnlyList<BankAccountDto>>(dtos);
    }
}
