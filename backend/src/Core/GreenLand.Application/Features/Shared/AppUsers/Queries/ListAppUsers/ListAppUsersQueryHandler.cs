using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Common.Queries;
using GreenLand.Application.Features.Shared.AppUsers.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.AppUsers.Queries.ListAppUsers;

public sealed class ListAppUsersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAppUsersQuery, Result<PagedResult<AppUserDto>>>
{
    public async Task<Result<PagedResult<AppUserDto>>> Handle(ListAppUsersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AppUsers.AsNoTracking().ApplyDeletedFilter(request.DeletedFilter);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(u =>
                u.Username.Contains(search) || u.Name.FirstName.Contains(search) ||
                u.Name.LastName.Contains(search) || u.ContactInfo.Email.Contains(search));
        }

        // Per-column header filters: narrower than Search, ANDed on top of it rather than replacing it.
        if (!string.IsNullOrWhiteSpace(request.UsernameFilter))
        {
            var filter = request.UsernameFilter.Trim();
            query = query.Where(u => u.Username.Contains(filter));
        }

        if (!string.IsNullOrWhiteSpace(request.EmailFilter))
        {
            var filter = request.EmailFilter.Trim();
            query = query.Where(u => u.ContactInfo.Email.Contains(filter));
        }

        if (!string.IsNullOrWhiteSpace(request.RolesFilter))
        {
            var filter = request.RolesFilter.Trim();
            query = query.Where(u => u.Roles.Any(r => r.Name.Contains(filter)));
        }

        query = query.OrderBy(u => u.Username).ThenBy(u => u.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(u => new AppUserDto(
                u.Id, u.Username, u.Name.FirstName, u.Name.LastName, u.ContactInfo.Email, u.ContactInfo.PhoneNumber,
                u.IsActive, u.CreatedAt, u.Roles.Select(r => r.Name).ToList(), u.IsDeleted, u.DeletedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<AppUserDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
