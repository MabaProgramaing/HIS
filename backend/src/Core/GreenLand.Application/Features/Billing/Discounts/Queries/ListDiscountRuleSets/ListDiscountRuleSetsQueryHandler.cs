using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Discounts.Queries.ListDiscountRuleSets;

public sealed class ListDiscountRuleSetsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDiscountRuleSetsQuery, Result<IReadOnlyList<DiscountRuleSetDto>>>
{
    public async Task<Result<IReadOnlyList<DiscountRuleSetDto>>> Handle(ListDiscountRuleSetsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.DiscountRuleSets.AsNoTracking().Include(s => s.Rules).AsQueryable();

        if (!request.IncludeInactive || request.ApplicableOn is not null)
            query = query.Where(s => s.IsActive);

        if (request.Direction is { } direction)
            query = query.Where(s => s.Direction == direction);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            var upper = term.ToUpperInvariant();
            var lower = term.ToLowerInvariant();
            query = query.Where(s => s.Code.Contains(upper) || s.NameEn.ToLower().Contains(lower) || (s.NameAr != null && s.NameAr.Contains(term)));
        }

        var sets = await query.OrderBy(s => s.Code).ToListAsync(cancellationToken);

        if (request.ApplicableOn is { } date)
        {
            // The same check pricing makes (DiscountRuleSet.AppliesTo), so the picker and the engine agree.
            var customerGroupId = request.CustomerId is { } customerId
                ? await dbContext.Customers.AsNoTracking().Where(c => c.Id == customerId).Select(c => c.CustomerGroupId).FirstOrDefaultAsync(cancellationToken)
                : null;

            sets = sets
                .Where(s => s.AppliesTo(new DiscountParty(s.Direction, date, request.CustomerId, customerGroupId, request.SupplierId, request.ContractId)))
                .ToList();
        }

        var customerIds = sets.Select(s => s.CustomerId).OfType<Guid>().Distinct().ToList();
        var groupIds = sets.Select(s => s.CustomerGroupId).OfType<Guid>().Distinct().ToList();
        var supplierIds = sets.Select(s => s.SupplierId).OfType<Guid>().Distinct().ToList();
        var contractIds = sets.Select(s => s.ContractId).OfType<Guid>().Distinct().ToList();
        var itemIds = sets.SelectMany(s => s.Rules).Select(r => r.ItemId).OfType<Guid>().Distinct().ToList();
        var categoryIds = sets.SelectMany(s => s.Rules).Select(r => r.ItemCategoryId).OfType<Guid>().Distinct().ToList();

        var customers = await dbContext.Customers.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);
        var groups = await dbContext.CustomerGroups.AsNoTracking().Where(g => groupIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.Code, cancellationToken);
        var suppliers = await dbContext.BillingSuppliers.AsNoTracking().Where(s => supplierIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Code, cancellationToken);
        var contracts = await dbContext.Contracts.AsNoTracking().Where(c => contractIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);
        var items = await dbContext.Items.AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);
        var categories = await dbContext.ItemCategories.AsNoTracking().Where(c => categoryIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        static string? CodeOf(IReadOnlyDictionary<Guid, string> codes, Guid? id) => id is { } key ? codes.GetValueOrDefault(key) : null;

        var dtos = sets
            .Select(s => new DiscountRuleSetDto(
                s.Id, s.Code, s.NameEn, s.NameAr, s.Kind, s.Direction, s.Application, s.EffectiveFrom, s.EffectiveTo,
                s.CustomerId, CodeOf(customers, s.CustomerId),
                s.CustomerGroupId, CodeOf(groups, s.CustomerGroupId),
                s.SupplierId, CodeOf(suppliers, s.SupplierId),
                s.ContractId, CodeOf(contracts, s.ContractId),
                s.IsActive,
                s.Rules.OrderBy(r => r.SortOrder)
                    .Select(r => new DiscountRuleDto(
                        r.Id, r.SortOrder, r.Stage, r.ValueType, r.Value,
                        r.ItemId, CodeOf(items, r.ItemId), r.ItemCategoryId, CodeOf(categories, r.ItemCategoryId),
                        r.MinimumQuantity, r.MinimumAmount))
                    .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<DiscountRuleSetDto>>(dtos);
    }
}
