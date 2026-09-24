using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Credentials.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.ListCredentials;

public sealed class ListCredentialsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCredentialsQuery, Result<PagedResult<CredentialDto>>>
{
    public async Task<Result<PagedResult<CredentialDto>>> Handle(ListCredentialsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Credentials.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(c => c.EmployeeId == request.EmployeeId);

        if (request.Category is not null)
            query = query.Where(c => c.Category == request.Category);

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        if (request.CurrentVersionOnly)
            query = query.Where(c => c.IsCurrentVersion);

        var joined =
            from c in query
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            orderby c.CreatedAt descending, c.Id
            select new { c, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new CredentialDto(
                x.c.Id, x.c.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber, x.c.Category.ToString(),
                x.c.CredentialNumber, x.c.IssuingAuthority, x.c.IssuingCountry, x.c.IssueDate, x.c.ExpiryDate, x.c.Status.ToString(),
                x.c.VerifiedBy, x.c.VerificationDate, x.c.VerificationMethod, x.c.VerificationSource, x.c.IsPrimarySourceVerified,
                x.c.Notes, x.c.Restrictions, x.c.Version, x.c.SupersedesCredentialId, x.c.IsCurrentVersion, x.c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<CredentialDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
