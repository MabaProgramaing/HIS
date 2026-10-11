using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Accruals.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Accruals.Queries.ListAccruals;

public sealed class ListAccrualsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAccrualsQuery, Result<IReadOnlyList<AccrualDto>>>
{
    public async Task<Result<IReadOnlyList<AccrualDto>>> Handle(ListAccrualsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Accruals.AsNoTracking();

        if (request.Status is not null && Enum.TryParse<AccrualStatus>(request.Status, out var status))
            query = query.Where(a => a.Status == status);

        if (request.CompanyId is { } companyId)
            query = query.Where(a => a.CompanyId == companyId);

        var accruals = await query.OrderByDescending(a => a.EntryDate).ThenByDescending(a => a.Number).ToListAsync(cancellationToken);

        var accountIds = accruals.SelectMany(a => new[] { a.AccrualAccountId, a.RecognitionAccountId }).Distinct().ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => (a.Code, a.Name), cancellationToken);

        var dtos = accruals.Select(a => new AccrualDto(
            a.Id, a.Number, a.Type.ToString(),
            a.AccrualAccountId, accountsById[a.AccrualAccountId].Code, accountsById[a.AccrualAccountId].Name,
            a.RecognitionAccountId, accountsById[a.RecognitionAccountId].Code, accountsById[a.RecognitionAccountId].Name,
            a.Amount, a.EntryDate, a.Description, a.Status.ToString(), a.JournalEntryId, a.ReversalJournalEntryId, a.CompanyId))
            .ToList();

        return Result.Success<IReadOnlyList<AccrualDto>>(dtos);
    }
}
