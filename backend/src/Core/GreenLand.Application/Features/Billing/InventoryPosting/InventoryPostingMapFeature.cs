using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.InventoryPosting;

public sealed record InventoryPostingAccountMapDto(
    Guid Id, InventoryPostingPurpose Purpose, Guid? FacilityId, Guid AccountId, string AccountCode, string AccountName, bool IsActive);

/// <summary>Which ledger account each inventory posting purpose lands in (spec §27) -- the central rows and any
/// per-facility overrides.</summary>
public sealed record ListInventoryPostingAccountMapsQuery : IQuery<Result<IReadOnlyList<InventoryPostingAccountMapDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:posting-rules:read";
}

public sealed class ListInventoryPostingAccountMapsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInventoryPostingAccountMapsQuery, Result<IReadOnlyList<InventoryPostingAccountMapDto>>>
{
    public async Task<Result<IReadOnlyList<InventoryPostingAccountMapDto>>> Handle(ListInventoryPostingAccountMapsQuery request, CancellationToken cancellationToken)
    {
        var maps = await dbContext.InventoryPostingAccountMaps.AsNoTracking()
            .Join(dbContext.Accounts.AsNoTracking(), m => m.AccountId, a => a.Id,
                (m, a) => new InventoryPostingAccountMapDto(m.Id, m.Purpose, m.FacilityId, m.AccountId, a.Code, a.Name, m.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<InventoryPostingAccountMapDto>>(
            maps.OrderBy(m => m.Purpose).ThenBy(m => m.FacilityId is not null).ToList());
    }
}

/// <summary>
/// Points an inventory posting purpose at a ledger account, centrally (no facility) or for one facility, creating the
/// mapping if there is none. With <paramref name="AccountId"/> null the mapping is switched off instead -- for Cost of
/// Goods Sold that means deliveries cost to Consumption Expense again, which is what they did before COGS existed.
/// </summary>
[CrossFacilityByDesign(
    "FacilityId names the facility whose posting-account override is being written (null is the central row), not a filter on a read. Scoping it would silently redirect finance's override to the caller's own site. Who may map accounts for another facility is answered by the permission on this request.")]
public sealed record SetInventoryPostingAccountCommand(InventoryPostingPurpose Purpose, Guid? FacilityId, Guid? AccountId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:posting-rules:write";
}

public sealed class SetInventoryPostingAccountCommandValidator : AbstractValidator<SetInventoryPostingAccountCommand>
{
    public SetInventoryPostingAccountCommandValidator()
    {
        RuleFor(x => x.Purpose).IsInEnum();
        RuleFor(x => x.FacilityId).NotEqual(Guid.Empty);
        RuleFor(x => x.AccountId).NotEqual(Guid.Empty);
    }
}

public sealed class SetInventoryPostingAccountCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetInventoryPostingAccountCommand, Result>
{
    public async Task<Result> Handle(SetInventoryPostingAccountCommand request, CancellationToken cancellationToken)
    {
        var map = await dbContext.InventoryPostingAccountMaps
            .FirstOrDefaultAsync(m => m.Purpose == request.Purpose && m.FacilityId == request.FacilityId, cancellationToken);

        if (request.AccountId is not { } accountId)
        {
            if (map is not null)
                map.SetActive(false);

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }

        var account = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId, cancellationToken);

        if (account is null || !account.IsPostingAccount || !account.IsActive)
        {
            return Result.Failure(Error.Validation(
                "InventoryPostingAccount.InvalidAccount", "The account must exist, be active and accept postings."));
        }

        if (map is null)
        {
            dbContext.InventoryPostingAccountMaps.Add(InventoryPostingAccountMap.Create(request.Purpose, accountId, request.FacilityId));
        }
        else
        {
            map.PointAt(accountId);
            map.SetActive(true);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
