using GreenLand.Application.Common.Models;
using GreenLand.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Queries;

/// <summary>
/// The sanctioned way for a list query to see past the global soft-delete filter (the single-row
/// equivalent is <see cref="Interfaces.IGenericRepository{T}.GetByIdIncludingDeletedAsync"/>).
/// <see cref="DeletedFilter.ActiveOnly"/> is a no-op -- the global filter (`e => !e.IsDeleted`,
/// applied to every <see cref="AuditableEntity"/> in `ApplicationDbContext.OnModelCreating`) already
/// does that. The other two values call `IgnoreQueryFilters()`, which only lifts that one filter --
/// it isn't combined with facility-scoping or anything else.
/// </summary>
public static class DeletedFilterQueryExtensions
{
    public static IQueryable<T> ApplyDeletedFilter<T>(this IQueryable<T> query, DeletedFilter filter)
        where T : AuditableEntity
    {
        return filter switch
        {
            DeletedFilter.ActiveOnly => query,
            DeletedFilter.DeletedOnly => query.IgnoreQueryFilters().Where(e => e.IsDeleted),
            DeletedFilter.All => query.IgnoreQueryFilters(),
            _ => query,
        };
    }
}
