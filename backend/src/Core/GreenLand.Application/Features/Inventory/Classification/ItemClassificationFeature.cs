using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Classification;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record ItemClassificationDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    AbcClass? Abc,
    VedClass? Ved,
    string? CombinedClass,
    decimal? AnnualConsumptionValue,
    decimal? CumulativeValuePercent,
    DateTimeOffset? AbcCalculatedAt,
    DateOnly? AbcPeriodStart,
    DateOnly? AbcPeriodEnd,
    Guid? VedSetByUserId,
    DateTimeOffset? VedSetAt,
    string? VedRationale,
    int? SuggestedCountIntervalDays);

public sealed record AbcAnalysisResultDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    int ItemsAnalysed,
    int ClassA,
    int ClassB,
    int ClassC,
    decimal TotalConsumptionValue,
    decimal ClassAValueShare);

// ---- Run the ABC analysis ---------------------------------------------------------------------

public sealed record RunAbcAnalysisCommand(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal ClassAThresholdPercent = 80m,
    decimal ClassBThresholdPercent = 95m) : ICommand<Result<AbcAnalysisResultDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:classification:run";

    public string EntityName => "ItemClassification";
}

/// <summary>
/// Classifies items by consumption value over a period (spec §25).
///
/// The method is the standard Pareto cut: rank items by what was actually consumed × what it costs,
/// accumulate down the ranking, and draw the A/B line where cumulative value crosses ~80% and B/C at
/// ~95%. Both cut-points are parameters, because the conventional figures are a rule of thumb and a
/// hospital's curve is not obliged to match them.
///
/// Two decisions worth stating. Consumption is measured from <b>issues</b>, not purchases — what left
/// the shelf is what the hospital actually uses, and buying patterns lag or lead it. And cost comes
/// from the most recent receipt that recorded one; items never received at a recorded cost contribute
/// zero and fall into C, which is the honest answer rather than inventing a price for them.
///
/// VED is never touched here. See <see cref="ItemClassification"/> for why.
/// </summary>
public sealed class RunAbcAnalysisCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RunAbcAnalysisCommand, Result<AbcAnalysisResultDto>>
{
    public async Task<Result<AbcAnalysisResultDto>> Handle(
        RunAbcAnalysisCommand request, CancellationToken cancellationToken)
    {
        if (request.PeriodEnd < request.PeriodStart)
            return Result.Failure<AbcAnalysisResultDto>(Error.Validation("Abc.InvalidPeriod", "The period ends before it starts."));

        if (request.ClassAThresholdPercent is <= 0 or >= 100
            || request.ClassBThresholdPercent <= request.ClassAThresholdPercent
            || request.ClassBThresholdPercent >= 100)
        {
            return Result.Failure<AbcAnalysisResultDto>(Error.Validation(
                "Abc.InvalidThresholds", "Thresholds must rise through 0 < A < B < 100."));
        }

        var from = new DateTimeOffset(request.PeriodStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var to = new DateTimeOffset(request.PeriodEnd.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        // Filtered and totalled in the database. This used to read every Issue transaction ever
        // recorded and then keep the period, because SQLite -- which only the test fixture uses --
        // cannot compare DateTimeOffset in a WHERE clause. ABC analysis is run over a period by
        // definition, so the whole history was never the question.
        var consumedByItem = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.Type == InventoryTransactionType.Issue && t.CreatedAt >= from && t.CreatedAt <= to)
            .GroupBy(t => t.ItemId)
            .Select(g => new { ItemId = g.Key, Quantity = g.Sum(t => t.Quantity) })
            .ToDictionaryAsync(g => g.ItemId, g => g.Quantity, cancellationToken);

        if (consumedByItem.Count == 0)
        {
            return Result.Success(new AbcAnalysisResultDto(
                request.PeriodStart, request.PeriodEnd, 0, 0, 0, 0, 0m, 0m));
        }

        var itemIds = consumedByItem.Keys.ToList();

        // Most recent recorded cost per item. Receipt lines are not auditable entities and carry no
        // CreatedAt, but their ids are time-ordered GUIDs, so ordering by id is ordering by time. The
        // "latest per item" is a correlated subquery, so one row per item comes back rather than every
        // priced receipt line the items ever had.
        var pricedLines = dbContext.GoodsReceiptLines.AsNoTracking().Where(l => l.UnitCost != null);

        var costByItem = await pricedLines
            .Where(l => itemIds.Contains(l.ItemId))
            .Where(l => l.Id == pricedLines
                .Where(x => x.ItemId == l.ItemId)
                .OrderByDescending(x => x.Id)
                .Select(x => x.Id)
                .First())
            .Select(l => new { l.ItemId, UnitCost = l.UnitCost!.Value })
            .ToDictionaryAsync(l => l.ItemId, l => l.UnitCost, cancellationToken);

        var ranked = consumedByItem
            .Select(kv => new
            {
                ItemId = kv.Key,
                Value = kv.Value * costByItem.GetValueOrDefault(kv.Key, 0m),
            })
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.ItemId)
            .ToList();

        var totalValue = ranked.Sum(x => x.Value);

        var existing = await dbContext.ItemClassifications
            .Where(c => itemIds.Contains(c.ItemId))
            .ToDictionaryAsync(c => c.ItemId, cancellationToken);

        var now = dateTimeProvider.UtcNow;
        var cumulative = 0m;
        var counts = new Dictionary<AbcClass, int> { [AbcClass.A] = 0, [AbcClass.B] = 0, [AbcClass.C] = 0 };
        var classAValue = 0m;

        foreach (var row in ranked)
        {
            // Classified on the cumulative share *before* this item is added, which is what makes the
            // Pareto cut work: the highest-value item is class A by definition, whereas testing the
            // share after adding it would push a single dominant item straight past every threshold
            // into C.
            var cumulativeBefore = totalValue > 0 ? cumulative / totalValue * 100m : 100m;

            cumulative += row.Value;

            // With no recorded costs at all every item is worth zero; classifying the whole catalogue
            // as A because 0/0 rounds to nothing useful would be actively misleading, so they go to C.
            var cumulativePercent = totalValue > 0 ? cumulative / totalValue * 100m : 100m;

            var abc = totalValue <= 0
                ? AbcClass.C
                : cumulativeBefore < request.ClassAThresholdPercent
                    ? AbcClass.A
                    : cumulativeBefore < request.ClassBThresholdPercent
                        ? AbcClass.B
                        : AbcClass.C;

            counts[abc]++;
            if (abc == AbcClass.A)
                classAValue += row.Value;

            if (!existing.TryGetValue(row.ItemId, out var classification))
            {
                classification = ItemClassification.Create(row.ItemId);
                await unitOfWork.Repository<ItemClassification>().AddAsync(classification, cancellationToken);
                existing[row.ItemId] = classification;
            }

            classification.ApplyAbc(abc, row.Value, cumulativePercent, request.PeriodStart, request.PeriodEnd, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new AbcAnalysisResultDto(
            request.PeriodStart, request.PeriodEnd, ranked.Count,
            counts[AbcClass.A], counts[AbcClass.B], counts[AbcClass.C],
            totalValue, totalValue > 0 ? classAValue / totalValue * 100m : 0m));
    }
}

// ---- Set VED ---------------------------------------------------------------------------------

public sealed record SetItemVedCommand(Guid ItemId, VedClass Ved, string? Rationale)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:classification:write";

    public string EntityName => "ItemClassification";

    public string? EntityId => ItemId.ToString();
}

/// <summary>
/// Records the clinical criticality call (spec §25). Separately permissioned from running the ABC
/// analysis, because the two are different acts: one is arithmetic anybody may re-run, the other is a
/// judgement about what happens to a patient when this item is not there.
/// </summary>
public sealed class SetItemVedCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : IRequestHandler<SetItemVedCommand, Result>
{
    public async Task<Result> Handle(SetItemVedCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure(Error.Validation("Classification.InvalidItem", "The specified item does not exist."));

        var classification = await dbContext.ItemClassifications
            .FirstOrDefaultAsync(c => c.ItemId == request.ItemId, cancellationToken);

        if (classification is null)
        {
            classification = ItemClassification.Create(request.ItemId);
            await unitOfWork.Repository<ItemClassification>().AddAsync(classification, cancellationToken);
        }

        classification.SetVed(request.Ved, currentUserService.UserId, dateTimeProvider.UtcNow, request.Rationale);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

public sealed record ListItemClassificationsQuery(
    AbcClass? Abc = null,
    VedClass? Ved = null,
    Guid? ItemId = null,
    bool UnclassifiedOnly = false) : IQuery<Result<IReadOnlyList<ItemClassificationDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:classification:read";
}

public sealed class ListItemClassificationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListItemClassificationsQuery, Result<IReadOnlyList<ItemClassificationDto>>>
{
    public async Task<Result<IReadOnlyList<ItemClassificationDto>>> Handle(
        ListItemClassificationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ItemClassifications.AsNoTracking();

        if (request.Abc is { } abc)
            query = query.Where(c => c.Abc == abc);

        if (request.Ved is { } ved)
            query = query.Where(c => c.Ved == ved);

        if (request.ItemId is { } itemId)
            query = query.Where(c => c.ItemId == itemId);

        if (request.UnclassifiedOnly)
            query = query.Where(c => c.Ved == null);

        var rows = await (
            from c in query
            join i in dbContext.Items.AsNoTracking() on c.ItemId equals i.Id
            select new { c, i.Code, i.Name, i.ArabicName })
            .ToListAsync(cancellationToken);

        // Projected in memory so the entity's own CombinedClass and count-interval rules are used
        // rather than being restated in a query the database would have to translate.
        var result = rows
            .Select(r => new ItemClassificationDto(
                r.c.Id, r.c.ItemId, r.Code, r.Name, r.ArabicName,
                r.c.Abc, r.c.Ved, r.c.CombinedClass, r.c.AnnualConsumptionValue, r.c.CumulativeValuePercent,
                r.c.AbcCalculatedAt, r.c.AbcPeriodStart, r.c.AbcPeriodEnd,
                r.c.VedSetByUserId, r.c.VedSetAt, r.c.VedRationale, r.c.SuggestedCountIntervalDays))
            .OrderBy(d => d.Abc ?? AbcClass.C)
            .ThenBy(d => d.Ved ?? VedClass.Desirable)
            .ThenByDescending(d => d.AnnualConsumptionValue ?? 0m)
            .ToList();

        return Result.Success<IReadOnlyList<ItemClassificationDto>>(result);
    }
}

/// <summary>
/// Items whose criticality nobody has judged yet. Worth a screen of its own: an unclassified item is
/// treated as low-priority by every downstream policy, so a Vital item nobody got round to marking is
/// silently under-protected.
/// </summary>
public sealed record GetUnclassifiedItemsQuery(int Limit = 100)
    : IQuery<Result<IReadOnlyList<ItemClassificationDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:classification:read";
}

public sealed class GetUnclassifiedItemsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetUnclassifiedItemsQuery, Result<IReadOnlyList<ItemClassificationDto>>>
{
    public async Task<Result<IReadOnlyList<ItemClassificationDto>>> Handle(
        GetUnclassifiedItemsQuery request, CancellationToken cancellationToken)
    {
        var limit = request.Limit <= 0 ? 100 : request.Limit;

        // "Not yet VED-classified" is a NOT EXISTS against the classifications, not a list of every
        // classified item id shipped over and matched here.
        var items = await dbContext.Items.AsNoTracking()
            .Where(i => i.IsActive && !dbContext.ItemClassifications.Any(c => c.ItemId == i.Id && c.Ved != null))
            .OrderBy(i => i.Code)
            .Take(limit)
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToListAsync(cancellationToken);

        var pageItemIds = items.Select(i => i.Id).ToList();

        var abcByItem = await dbContext.ItemClassifications.AsNoTracking()
            .Where(c => c.Ved == null && pageItemIds.Contains(c.ItemId))
            .ToDictionaryAsync(c => c.ItemId, cancellationToken);

        var result = items
            .Select(i =>
            {
                abcByItem.TryGetValue(i.Id, out var c);
                return new ItemClassificationDto(
                    c?.Id ?? Guid.Empty, i.Id, i.Code, i.Name, i.ArabicName,
                    c?.Abc, null, null, c?.AnnualConsumptionValue, c?.CumulativeValuePercent,
                    c?.AbcCalculatedAt, c?.AbcPeriodStart, c?.AbcPeriodEnd,
                    null, null, null, c?.SuggestedCountIntervalDays);
            })
            .ToList();

        return Result.Success<IReadOnlyList<ItemClassificationDto>>(result);
    }
}
