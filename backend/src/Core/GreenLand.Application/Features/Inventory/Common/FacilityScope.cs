using System.Linq.Expressions;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Common;

/// <summary>
/// The inventory flavour of <see cref="IFacilityScopedReportQuery"/>: same contract, inventory's own
/// cross-facility permission. A query implements this and exposes a settable <c>FacilityId</c>;
/// <c>FacilityScopeBehavior</c> forces it to the caller's facility where a restriction applies, and the
/// handler filters with <see cref="FacilityScope"/>.
/// </summary>
public interface IInventoryFacilityScopedQuery : IFacilityScopedReportQuery
{
    /// <summary>Inventory's own, so a storekeeper's reach is not decided by an HR report permission.</summary>
    string IFacilityScopedReportQuery.CrossFacilityPermissionCode => "inventory:reports:cross-facility:read";
}

/// <summary>
/// The other answer: a list with no warehouse dimension at all -- master data (items, suppliers,
/// units, the warehouses themselves) or something deliberately estate-wide (a product recall is a
/// safety notice; hiding it from a site would be the opposite of the point). Declaring it is what
/// keeps the coverage guard honest: every inventory list says which of the two it is, so a new one
/// cannot forget to decide.
/// </summary>
public interface IFacilityAgnosticQuery;

/// <summary>
/// One place that says what "in this facility" means for an inventory row.
///
/// Scoping runs through the warehouse. Most inventory documents carry no facility of their own -- the
/// ledger's governing rule is one source of truth, and a facility copied onto every movement, receipt
/// and reservation would be a second one to keep in step -- so a row is in a facility when the
/// warehouse it names belongs to it. The few aggregates that do carry a facility (a purchase
/// requisition, an ASN) filter on that directly.
///
/// A null facility means no restriction: <c>FacilityScopeBehavior</c> leaves an unscoped caller's
/// request untouched, and these extensions leave the query untouched too.
/// </summary>
public static class FacilityScope
{
    /// <summary>Rows whose warehouse (by <paramref name="warehouseId"/>) belongs to the facility.</summary>
    public static IQueryable<T> InFacility<T>(
        this IQueryable<T> query,
        IApplicationDbContext dbContext,
        Guid? facilityId,
        Expression<Func<T, Guid>> warehouseId)
    {
        if (facilityId is not { } id)
            return query;

        var warehouseIds = dbContext.Warehouses.Where(w => w.FacilityId == id).Select(w => w.Id);

        return query.Where(Contains(warehouseIds, warehouseId));
    }

    /// <summary>
    /// Rows whose warehouse belongs to the facility, for a nullable warehouse column. A row with no
    /// warehouse at all is never "in" a facility and is hidden from a restricted caller.
    /// </summary>
    public static IQueryable<T> InFacility<T>(
        this IQueryable<T> query,
        IApplicationDbContext dbContext,
        Guid? facilityId,
        Expression<Func<T, Guid?>> warehouseId)
    {
        if (facilityId is not { } id)
            return query;

        var warehouseIds = dbContext.Warehouses.Where(w => w.FacilityId == id).Select(w => (Guid?)w.Id);

        return query.Where(Contains(warehouseIds, warehouseId));
    }

    /// <summary>
    /// Rows touching the facility through either of two warehouses -- a transfer is visible to both
    /// the sending and the receiving site.
    /// </summary>
    public static IQueryable<T> InFacility<T>(
        this IQueryable<T> query,
        IApplicationDbContext dbContext,
        Guid? facilityId,
        Expression<Func<T, Guid>> sourceWarehouseId,
        Expression<Func<T, Guid>> destinationWarehouseId)
    {
        if (facilityId is not { } id)
            return query;

        var warehouseIds = dbContext.Warehouses.Where(w => w.FacilityId == id).Select(w => w.Id);

        var parameter = Expression.Parameter(typeof(T), "row");
        var either = Expression.OrElse(
            Rebind(Contains(warehouseIds, sourceWarehouseId), parameter),
            Rebind(Contains(warehouseIds, destinationWarehouseId), parameter));

        return query.Where(Expression.Lambda<Func<T, bool>>(either, parameter));
    }

    /// <summary>
    /// Rows whose last known warehouse belongs to the facility, <b>or that have none yet</b>. For a
    /// registered tag nobody has read, there is no site to hide it from -- and it is exactly the tag a
    /// storekeeper is about to bind.
    /// </summary>
    public static IQueryable<T> InFacilityOrUnplaced<T>(
        this IQueryable<T> query,
        IApplicationDbContext dbContext,
        Guid? facilityId,
        Expression<Func<T, Guid?>> warehouseId)
    {
        if (facilityId is not { } id)
            return query;

        var warehouseIds = dbContext.Warehouses.Where(w => w.FacilityId == id).Select(w => (Guid?)w.Id);

        var parameter = warehouseId.Parameters[0];
        var isNull = Expression.Equal(warehouseId.Body, Expression.Constant(null, typeof(Guid?)));
        var placed = Expression.Call(typeof(Queryable), nameof(Queryable.Contains), [typeof(Guid?)], Expression.Constant(warehouseIds), warehouseId.Body);

        return query.Where(Expression.Lambda<Func<T, bool>>(Expression.OrElse(isNull, placed), parameter));
    }

    /// <summary>Rows that carry the facility themselves.</summary>
    public static IQueryable<T> InFacility<T>(
        this IQueryable<T> query,
        Guid? facilityId,
        Expression<Func<T, Guid?>> rowFacilityId)
    {
        if (facilityId is not { } id)
            return query;

        var parameter = rowFacilityId.Parameters[0];
        var equals = Expression.Equal(rowFacilityId.Body, Expression.Constant(id, typeof(Guid?)));

        return query.Where(Expression.Lambda<Func<T, bool>>(equals, parameter));
    }

    /// <summary>
    /// Whether a warehouse named outright by the request belongs to the facility. A single-warehouse
    /// read (a balance, a bin list) either is or is not in scope; the answer for a warehouse outside it
    /// is the same NotFound an unknown id gets, so the shape of the response reveals nothing.
    /// </summary>
    public static async Task<bool> ContainsWarehouseAsync(
        IApplicationDbContext dbContext, Guid? facilityId, Guid warehouseId, CancellationToken cancellationToken)
    {
        if (facilityId is not { } id)
            return true;

        return await dbContext.Warehouses.AnyAsync(w => w.Id == warehouseId && w.FacilityId == id, cancellationToken);
    }

    /// <summary>The warehouse ids of a facility, for handlers that filter a materialised list.</summary>
    public static IQueryable<Guid> WarehouseIds(IApplicationDbContext dbContext, Guid facilityId) =>
        dbContext.Warehouses.Where(w => w.FacilityId == facilityId).Select(w => w.Id);

    /// <summary>The body of <paramref name="lambda"/> re-pointed at <paramref name="parameter"/>, so two selectors can share one.</summary>
    private static Expression Rebind<T>(Expression<Func<T, bool>> lambda, ParameterExpression parameter) =>
        new ParameterReplacer(lambda.Parameters[0], parameter).Visit(lambda.Body);

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }

    private static Expression<Func<T, bool>> Contains<T, TKey>(IQueryable<TKey> keys, Expression<Func<T, TKey>> key)
    {
        // Builds `row => keys.Contains(key(row))` without Expression.Invoke on the key selector, so the
        // provider sees a plain member access it can translate to `WHERE x.WarehouseId IN (SELECT ...)`.
        var parameter = key.Parameters[0];
        var contains = Expression.Call(
            typeof(Queryable), nameof(Queryable.Contains), [typeof(TKey)],
            Expression.Constant(keys), key.Body);

        return Expression.Lambda<Func<T, bool>>(contains, parameter);
    }
}
